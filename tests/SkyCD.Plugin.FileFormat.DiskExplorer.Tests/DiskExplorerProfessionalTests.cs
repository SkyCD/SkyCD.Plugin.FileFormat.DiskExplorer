using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Parsing;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Parsing;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Tests;

public sealed class DiskExplorerProfessionalTests
{
    private static readonly string FixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DiskExplorerProfessional");

    [Theory]
    [InlineData("skycd-source.xml")]
    [InlineData("skycd-source.csv")]
    [InlineData("skycd-source.tsv")]
    [InlineData("report.html")]
    public async Task AuthenticReportsRecoverTheSameVolumeAndNestedFile(string fileName)
    {
        var plugin = GetPlugin(fileName);
        var result = await ReadFileAsync(plugin, Path.Combine(FixturePath, fileName));
        Assert.True(result.Success, result.Error);
        var rows = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(result.Payload);
        var volume = Assert.Single(rows, row => Equals(row["type"], "media"));
        Assert.Equal("skycd-source", volume["name"]);
        Assert.Equal(870947226L, volume["size"]);
        var folder = Assert.Single(rows, row => Equals(row["id"], "folder:skycd-source/EdgeCases/attributes"));
        var file = Assert.Single(rows, row => Equals(row["name"], "hidden_file.txt"));
        Assert.Equal(folder["id"], file["parentId"]);
        Assert.Equal(2048L, file["size"]);
        var properties = Assert.IsType<Dictionary<string, object?>>(file["properties"]);
        Assert.Equal("2026-12-11", properties["DateNormalized"]);
        Assert.Equal("07:06:24", properties["TimeNormalized"]);
        var archive = Assert.Single(rows, row => Equals(row["name"], "sample_archive.zip"));
        Assert.Equal(10, rows.Count(row => Equals(row["parentId"], archive["id"])));

        if (result.Payload is DiskExplorerHtmlReportDocument html)
        {
            Assert.Equal(231, html.Summary.PagesVisited);
        }
    }

    [Fact]
    public async Task AuthenticDedMatchesReportEntryCountsAndPreservesExactFileMetadata()
    {
        var result = await ReadFileAsync(new DedPlugin(), Path.Combine(FixturePath, "skycd-source.ded"));
        Assert.True(result.Success, result.Error);
        var document = Assert.IsType<DedReportDocument>(result.Payload);
        Assert.Equal(0x01DD895DB9651353ul, document.Database.CreationFileTime);
        Assert.Equal(1, document.Summary.Volumes);
        Assert.Equal(159, document.Summary.Folders);
        Assert.Equal(70, document.Summary.Archives);
        Assert.Equal(4851, document.Summary.Files);

        var volume = Assert.Single(document.Database.Objects, entry => entry.Kind == DedObjectKind.Volume);
        Assert.Equal("skycd-source", volume.Name.Value);
        Assert.Equal(4861u, volume.FileCount);
        Assert.Equal(870942060ul, volume.AggregateSize);
        var edgeCases = Assert.Single(document.Database.Objects, entry => entry.Name.Value == "EdgeCases");
        var attributes = Assert.Single(document.Database.Objects, entry => entry.Name.Value == "attributes");
        Assert.Equal(volume.ObjectId, edgeCases.ParentId);
        Assert.Equal(edgeCases.ObjectId, attributes.ParentId);
        var hiddenFile = Assert.Single(document.Database.Objects, entry => entry.Name.Value == "hidden_file.txt");
        Assert.Equal(attributes.ObjectId, hiddenFile.ParentId);
        Assert.Equal(2048ul, hiddenFile.LogicalSize);
        Assert.Equal(2u, hiddenFile.Flags);
        var archive = Assert.Single(document.Database.Objects, entry => entry.Name.Value == "sample_archive.zip");
        Assert.Equal(DedObjectKind.Archive, archive.Kind);
        Assert.Equal(10, archive.ChildIds.Count);
    }

    [Fact]
    public void AuthenticDedReaderRejectsAnOutOfBoundsDirectoryTree()
    {
        var bytes = File.ReadAllBytes(Path.Combine(FixturePath, "skycd-source.ded"));
        var volumeStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DedFormat.HeaderSize, 4));
        const int directoryTreePointerOffset = 0x1B4;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(volumeStart + directoryTreePointerOffset, 4), uint.MaxValue);
        using var source = new MemoryStream(bytes);
        var exception = Assert.ThrowsAny<DedCorruptException>(() => DedReader.Read(source));
        Assert.Contains("volume section offset", exception.Message);
    }

    [Fact]
    public void XmlEnumeratesArchiveMembersIndependentlyOfDeclaredFileCount()
    {
        using var source = File.OpenRead(Path.Combine(FixturePath, "skycd-source.xml"));
        var catalog = DiskExplorerParser.Parse(source, default);
        var volume = Assert.Single(catalog.Items, item => item?.Kind == DiskExplorerElementKind.Volume);
        Assert.Equal("4 861", volume!.Fields[DiskExplorerField.Files]);
        Assert.Equal(159, catalog.Items.Count(item => item?.Kind == DiskExplorerElementKind.Folder));
        Assert.Equal(70, catalog.Items.Count(item => item?.Kind == DiskExplorerElementKind.Archive));
        Assert.Equal(4851, catalog.Items.Count(item => item?.Kind == DiskExplorerElementKind.File));
        Assert.Contains(catalog.Items, item => item?.ParentIndex >= 0
            && catalog.Items[item.ParentIndex]?.Kind == DiskExplorerElementKind.Archive);
    }

    [Fact]
    public async Task CsvDiagnosesAnUnquotedCommaInAFileName()
    {
        const string csv = "Volume,Folder,File,Mark,Size,Date,Time,Comments\r\n"
            + "Volume,,,,10 B,12/11/2026,12:54:32 PM,\r\n"
            + "Volume,.,one,two.txt,0,10 B,12/11/2026,12:54:32 PM,\r\n";
        var plugin = new DiskExplorerDelimitedPlugin();
        using var source = new MemoryStream(Encoding.ASCII.GetBytes(csv));
        var result = await plugin.ReadAsync(new FileFormatReadRequest
        {
            Source = source,
            FileName = "malformed.csv",
            FormatId = plugin.SupportedFormat.FormatId
        });
        Assert.False(result.Success);
        Assert.Contains("row 3", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("9", result.Error);
        Assert.Contains("8", result.Error);
    }

    [Theory]
    [InlineData("recreated.xml")]
    [InlineData("recreated.csv")]
    [InlineData("recreated.tsv")]
    [InlineData("recreated.html")]
    [InlineData("recreated.ded")]
    public async Task WriterRecreatesRepresentativeFixtureHierarchy(string fileName)
    {
        var xml = await ReadFileAsync(new DiskExplorerPlugin(), Path.Combine(FixturePath, "skycd-source.xml"));
        Assert.True(xml.Success, xml.Error);
        var document = Assert.IsType<DiskExplorerReportDocument>(xml.Payload);
        string[] names = ["skycd-source", "EdgeCases", "attributes", "hidden_file.txt", "readonly_file.txt"];
        var rows = document.Rows.Where(row => names.Contains((string)row["name"]!)).ToArray();
        using var workspace = new TestWorkspace();
        var outputPath = workspace.GetPath(fileName);
        var writer = GetPlugin(fileName);
        await using (var target = File.Create(outputPath))
        {
            var result = await writer.WriteAsync(new FileFormatWriteRequest
            {
                Target = target,
                FileName = fileName,
                FormatId = writer.SupportedFormat.FormatId,
                Payload = Path.GetExtension(fileName) is ".csv" or ".tsv"
                    ? new Delimited.Models.DiskExplorerDelimitedExportRequest
                    {
                        Rows = rows,
                        Separator = Path.GetExtension(fileName) == ".tsv" ? '\t' : ','
                    }
                    : rows
            });
            Assert.True(result.Success, result.Error);
        }

        var reopened = await ReadFileAsync(writer, outputPath);
        Assert.True(reopened.Success, reopened.Error);
        var recreated = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(reopened.Payload);
        Assert.Equal(names.Order(), recreated.Select(row => (string)row["name"]!).Order());
        var folder = Assert.Single(recreated, row => Equals(row["name"], "attributes"));
        Assert.All(recreated.Where(row => Equals(row["name"], "hidden_file.txt") || Equals(row["name"], "readonly_file.txt")),
            row => Assert.Equal(folder["id"], row["parentId"]));
    }

    private static IFileFormatPluginCapability GetPlugin(string name) => Path.GetExtension(name) switch
    {
        ".xml" => new DiskExplorerPlugin(),
        ".csv" or ".tsv" => new DiskExplorerDelimitedPlugin(),
        ".html" => new DiskExplorerHtmlPlugin(),
        ".ded" => new DedPlugin(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static async Task<FileFormatReadResult> ReadFileAsync(IFileFormatPluginCapability plugin, string path)
    {
        await using var source = File.OpenRead(path);
        Assert.True(Assert.IsAssignableFrom<IContentAwareFileFormatCapability>(plugin)
            .CanHandleContent(source, Path.GetFileName(path)));
        return await plugin.ReadAsync(new FileFormatReadRequest
        {
            Source = source,
            FileName = Path.GetFileName(path),
            SourcePath = path,
            FormatId = plugin.SupportedFormat.FormatId
        });
    }
}
