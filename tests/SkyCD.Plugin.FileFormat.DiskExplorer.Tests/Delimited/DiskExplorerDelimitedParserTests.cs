using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Import;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Parsing;
using SkyCD.Plugin.FileFormat.DiskExplorer.Models;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Tests.Delimited;

public sealed class DiskExplorerDelimitedParserTests
{
    private static readonly string FixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DiskExplorer");

    [Fact]
    public void CommaFixtureParsesMultilineQuotedField()
    {
        var import = ParseFixture("delimited-comma.csv");

        var file = FindItem(import, "file1.txt");
        Assert.Equal("Line one\nLine two, quoted", file.Fields[DiskExplorerField.Description]);
        Assert.Equal("1024", file.Fields[DiskExplorerField.Size]);
    }

    [Fact]
    public void TabFixtureParsesDoubledQuotesAndEmbeddedTabs()
    {
        var import = ParseFixture("delimited-tab.tsv");

        var sunset = FindItem(import, "sunset.jpg");
        Assert.Equal("Beach, \"sunny\" day", sunset.Fields[DiskExplorerField.Description]);
        Assert.Equal("3145728", sunset.Fields[DiskExplorerField.Size]);
        var cafe = FindItem(import, "café.txt");
        Assert.Equal("A\tB tabbed", cafe.Fields[DiskExplorerField.Description]);
    }

    [Fact]
    public void SemicolonFixtureKeepsUnknownColumnsAsExtensionMetadata()
    {
        var import = ParseFixture("delimited-semicolon.csv");

        var item = FindItem(import, "doc.txt");
        Assert.Equal("DiskExplorer.CUSTOMX", Assert.Single(import.Result.UnsupportedFields));
        Assert.Equal("extra-value", item.ExtraFields["DiskExplorer.CUSTOMX"]);
        Assert.Equal("100", item.Fields[DiskExplorerField.Size]);
        Assert.Equal(DiskExplorerElementKind.Folder, FindItem(import, "Docs").Kind);
    }

    [Fact]
    public void PipeFixtureDetectsPipeSeparator()
    {
        var import = ParseFixture("delimited-pipe-flat.txt");

        var item = FindItem(import, "loose.txt");
        Assert.Equal("10", item.Fields[DiskExplorerField.Size]);
        Assert.Equal("A-42", item.ExtraFields["DiskExplorer.SHELF"]);
    }

    [Fact]
    public void Windows1252FallbackDecodesLegacyFixture()
    {
        var import = ParseFixture("delimited-1252.csv");

        var item = FindItem(import, "café");
        Assert.Equal("naïve", item.Fields[DiskExplorerField.Description]);
    }

    [Fact]
    public void Utf8BomFixtureStripsBom()
    {
        var import = ParseFixture("delimited-utf8bom.tsv");

        var item = FindItem(import, "utf8.txt");
        Assert.Equal("7", item.Fields[DiskExplorerField.Size]);
    }

    [Fact]
    public void ValidUtf8WithoutBomIsDecodedAsUtf8()
    {
        var import = ParseText("NAME,DESC\nMúsica,naïve\n");

        var item = FindItem(import, "Música");
        Assert.Equal("naïve", item.Fields[DiskExplorerField.Description]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Utf16BomIsRejected(bool littleEndian)
    {
        var text = "NAME,DESC\nf,g\n";
        var body = littleEndian ? Encoding.Unicode.GetBytes(text) : Encoding.BigEndianUnicode.GetBytes(text);
        var bytes = new byte[body.Length + 2];
        bytes[0] = littleEndian ? (byte)0xFF : (byte)0xFE;
        bytes[1] = littleEndian ? (byte)0xFE : (byte)0xFF;
        Buffer.BlockCopy(body, 0, bytes, 2, body.Length);

        Assert.Throws<DiskExplorerDelimitedUnsupportedUtf16Exception>(() => ParseBytes(bytes));
    }

    [Fact]
    public void NonSeekableSourceIsRejected()
    {
        using var stream = new NonSeekableStream(Encoding.UTF8.GetBytes("NAME,DESC\nf,g\n"));

        Assert.Throws<DiskExplorerDelimitedNonSeekableSourceException>(
            () => DiskExplorerDelimitedParser.Parse(stream, null, default));
    }

    [Fact]
    public void QuoteInsideUnquotedFieldStaysLiteral()
    {
        var import = ParseText("NAME,DESC\nf,ab\"cd\n");

        Assert.Equal("ab\"cd", FindItem(import, "f").Fields[DiskExplorerField.Description]);
    }

    [Fact]
    public void QuoteInsideUnquotedFieldDoesNotProtectSeparator()
    {
        var exception = Assert.Throws<DiskExplorerDelimitedUnexpectedFieldCountException>(
            () => ParseText("NAME,DESC\nf,a\"b,c\n"));

        Assert.Contains("row 2", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("3 fields", exception.Message);
        Assert.Contains("expected 2", exception.Message);
    }

    [Fact]
    public void DoubledQuotesInsideQuotedFieldUnescape()
    {
        var import = ParseText("NAME,DESC\nf,\"say \"\"hi\"\"\"\n");

        Assert.Equal("say \"hi\"", FindItem(import, "f").Fields[DiskExplorerField.Description]);
    }

    [Fact]
    public void QuotedFieldSpanningLinesNormalizesLineBreaks()
    {
        var import = ParseText("NAME,DESC\nf,\"line1\r\nline2\"\nafter,ok\n");

        Assert.Equal("line1\nline2", FindItem(import, "f").Fields[DiskExplorerField.Description]);
        Assert.NotNull(FindItem(import, "after"));
    }

    [Fact]
    public void UnterminatedQuotedFieldReportsStartRow()
    {
        var exception = Assert.Throws<DiskExplorerDelimitedUnterminatedQuoteException>(
            () => ParseText("NAME,DESC\nf,\"unterminated\n"));

        Assert.Contains("row 2", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MissingHeaderIsReportedWithActionableMessage()
    {
        var exception = Assert.Throws<DiskExplorerDelimitedMissingHeaderException>(
            () => ParseText("FOO,BAR\n1,2\n"));

        Assert.Contains("comma", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NAME", exception.Message);
    }

    [Fact]
    public void EmptyAndWhitespaceInputAreReported()
    {
        Assert.Throws<DiskExplorerDelimitedEmptyInputException>(() => ParseText(string.Empty));
        Assert.Throws<DiskExplorerDelimitedEmptyInputException>(() => ParseText(" \n\t\n"));
    }

    [Fact]
    public void HeaderOnlyReportIsRejectedAsEmptyReport()
    {
        Assert.Throws<DiskExplorerDelimitedEmptyReportException>(() => ParseFixture("delimited-header-only.tsv"));
    }

    [Fact]
    public void AmbiguousSeparatorRequiresExtensionHint()
    {
        const string text = "NAME,SIZE,CUSTOM;TIME;TYPE\na,b,c\n";

        Assert.Throws<DiskExplorerDelimitedAmbiguousSeparatorException>(() => ParseText(text));

        var import = ParseText(text, "report.csv");
        Assert.Equal("a", FindItem(import, "a").Fields[DiskExplorerField.Name]);
        Assert.Equal("b", FindItem(import, "a").Fields[DiskExplorerField.Size]);
    }

    [Fact]
    public void InconsistentFieldCountReportsPhysicalRowNumber()
    {
        var exception = Assert.Throws<DiskExplorerDelimitedUnexpectedFieldCountException>(
            () => ParseFixture("delimited-inconsistent.csv"));

        Assert.Contains("row 3", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("3 fields", exception.Message);
        Assert.Contains("expected 2", exception.Message);
    }

    [Fact]
    public void InconsistentFieldCountAccountsForLeadingBlankLinesAndMultilineRows()
    {
        var exception = Assert.Throws<DiskExplorerDelimitedUnexpectedFieldCountException>(
            () => ParseText("\n\nNAME,SIZE\nok,\"line1\nline2\"\nbad,1,2\n"));

        Assert.Contains("row 6", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FieldLengthLimitIsEnforced()
    {
        const string text = "NAME,DESC\nf,123456789\n";

        var exception = Assert.Throws<DiskExplorerDelimitedFieldLengthLimitException>(
            () => ParseWithLimits(text, maxFieldChars: 8, maxRowChars: 100, maxRows: 100));
        Assert.Contains("row 2", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("8", exception.Message);

        var import = ParseWithLimits(text, maxFieldChars: 9, maxRowChars: 100, maxRows: 100);
        Assert.Equal("123456789", FindItem(import, "f").Fields[DiskExplorerField.Description]);
    }

    [Fact]
    public void RowLengthLimitIsEnforcedBeforeFieldLength()
    {
        const string text = "NAME,DESC\nf,123456789\n";

        var exception = Assert.Throws<DiskExplorerDelimitedRowLengthLimitException>(
            () => ParseWithLimits(text, maxFieldChars: 3, maxRowChars: 10, maxRows: 100));

        Assert.Contains("row 2", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("10", exception.Message);
    }

    [Fact]
    public void RowCountLimitIsEnforced()
    {
        const string allowed = "NAME,DESC\na,1\nb,2\n";
        Assert.NotNull(ParseWithLimits(allowed, maxFieldChars: 100, maxRowChars: 100, maxRows: 2));

        var exception = Assert.Throws<DiskExplorerDelimitedRowLimitException>(
            () => ParseWithLimits(allowed + "c,3\n", maxFieldChars: 100, maxRowChars: 100, maxRows: 2));
        Assert.Contains("2", exception.Message);
    }

    [Theory]
    [InlineData("delimited-comma.csv")]
    [InlineData("delimited-tab.tsv")]
    [InlineData("delimited-semicolon.csv")]
    [InlineData("delimited-pipe-flat.txt")]
    [InlineData("delimited-1252.csv")]
    [InlineData("delimited-utf8bom.tsv")]
    [InlineData("delimited-header-only.tsv")]
    public void RecognizerAcceptsDelimitedFixtures(string fileName)
    {
        using var stream = File.OpenRead(Path.Combine(FixturePath, fileName));

        Assert.True(DiskExplorerDelimitedRecognizer.IsDiskExplorerDelimited(stream));
        Assert.Equal(0, stream.Position);
    }

    [Theory]
    [InlineData("FOO,BAR\n1,2\n")]
    [InlineData("PhysicalPath,NAME\nx,y\n")]
    [InlineData("NAME,SIZE\n1,2,3\n")]
    public void RecognizerRejectsNonDelimitedText(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));

        Assert.False(DiskExplorerDelimitedRecognizer.IsDiskExplorerDelimited(stream));
    }

    [Fact]
    public void RecognizerRejectsFileWithoutDelimitedHeader()
    {
        using var stream = File.OpenRead(Path.Combine(FixturePath, "delimited-noheader.csv"));

        Assert.False(DiskExplorerDelimitedRecognizer.IsDiskExplorerDelimited(stream));
    }

    private static DiskExplorerDelimitedImport ParseFixture(string fileName)
    {
        using var stream = File.OpenRead(Path.Combine(FixturePath, fileName));
        return DiskExplorerDelimitedParser.Parse(stream, fileName, default);
    }

    private static DiskExplorerDelimitedImport ParseText(string text, string? fileNameHint = null)
        => ParseBytes(Encoding.UTF8.GetBytes(text), fileNameHint);

    private static DiskExplorerDelimitedImport ParseBytes(byte[] bytes, string? fileNameHint = null)
    {
        using var stream = new MemoryStream(bytes);
        return DiskExplorerDelimitedParser.Parse(stream, fileNameHint, default);
    }

    private static DiskExplorerDelimitedImport ParseWithLimits(
        string text, int maxFieldChars, int maxRowChars, long maxRows)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return DiskExplorerDelimitedParser.ParseWithLimits(
            stream, fileNameHint: null, default, maxFieldChars, maxRowChars, maxRows);
    }

    private static DiskExplorerItem FindItem(DiskExplorerDelimitedImport import, string name)
        => Assert.Single(
            import.Result.Items.OfType<DiskExplorerItem>(),
            item => item.Fields.TryGetValue(DiskExplorerField.Name, out var value) && value == name);

    private sealed class NonSeekableStream(byte[] content) : Stream
    {
        private readonly MemoryStream inner = new(content);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
