using SkyCD.Testing;
using SkyCD.SDK.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;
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
        using var result = await ReadFileAsync(plugin, Path.Combine(FixturePath, fileName));
        var rows = await result.Items.GetAll().ToListAsync();
        var volume = Assert.Single(rows, row => row.Kind == CatalogItemKind.Media);
        Assert.Equal("skycd-source", volume.Name);
        Assert.Equal(870947226L, volume.Size);
        var folder = Assert.Single(rows, row => row.Id == "folder:skycd-source/EdgeCases/attributes");
        var file = Assert.Single(rows, row => row.Name == "hidden_file.txt");
        Assert.Equal(folder.Id, file.ParentId);
        Assert.Equal(2048L, file.Size);
        Assert.Equal("2026-12-11", file.Properties["DateNormalized"]);
        Assert.Equal("07:06:24", file.Properties["TimeNormalized"]);
        var archive = Assert.Single(rows, row => row.Name == "sample_archive.zip");
        Assert.Equal(10, rows.Count(row => row.ParentId == archive.Id));

        if (result.Properties["importSummary"] is DiskExplorerHtmlImportSummary html)
        {
            Assert.Equal(231, html.PagesVisited);
        }
    }

    [Fact]
    public async Task AuthenticDedMatchesReportEntryCountsAndPreservesExactFileMetadata()
    {
        var path = Path.Combine(FixturePath, "skycd-source.ded");
        using var result = await ReadFileAsync(new DedPlugin(), path);
        var rows = await result.Items.GetAll().ToListAsync();
        Assert.Contains(rows, row => row.Name == "hidden_file.txt" && row.Size == 2048);
        var summary = Assert.IsType<DedImportSummary>(result.Properties["importSummary"]);
        Assert.Equal(1, summary.Volumes);
        Assert.Equal(159, summary.Folders);
        Assert.Equal(70, summary.Archives);
        Assert.Equal(4851, summary.Files);

        var document = await DedPlugin.ReadDocumentAsync(path);
        Assert.Equal(0x01DD895DB9651353ul, document.Database.CreationFileTime);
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
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath("malformed.csv");
        await File.WriteAllTextAsync(path, csv, Encoding.ASCII);
        using var result = new InMemoryCatalogRepository();
        var exception = await Assert.ThrowsAsync<DiskExplorerDelimitedUnexpectedFieldCountException>(
            () => plugin.ReadAsync(path, result));
        Assert.Contains("row 3", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("9", exception.Message);
        Assert.Contains("8", exception.Message);
    }

    [Theory]
    [InlineData("recreated.xml")]
    [InlineData("recreated.csv")]
    [InlineData("recreated.tsv")]
    [InlineData("recreated.html")]
    [InlineData("recreated.ded")]
    public async Task WriterRecreatesRepresentativeFixtureHierarchy(string fileName)
    {
        using var xml = await ReadFileAsync(new DiskExplorerPlugin(new RecordingTranslationService()), Path.Combine(FixturePath, "skycd-source.xml"));
        string[] names = ["skycd-source", "EdgeCases", "attributes", "hidden_file.txt", "readonly_file.txt"];
        var rows = await xml.Items.GetAll().Where(row => names.Contains(row.Name)).ToListAsync();
        using var workspace = new TestWorkspace();
        var outputPath = workspace.GetPath(fileName);
        var plugin = GetPlugin(fileName);
        var writer = Assert.IsAssignableFrom<IFileWriter>(plugin);
        var bytes = await writer.WriteAsync(outputPath, new InMemoryCatalogRepository(rows));
        Assert.Equal(new FileInfo(outputPath).Length, bytes);

        using var reopened = await ReadFileAsync(plugin, outputPath);
        var recreated = await reopened.Items.GetAll().ToListAsync();
        Assert.Equal(names.Order(), recreated.Select(row => row.Name).Order());
        var folder = Assert.Single(recreated, row => row.Name == "attributes");
        Assert.All(recreated.Where(row => row.Name is "hidden_file.txt" or "readonly_file.txt"),
            row => Assert.Equal(folder.Id, row.ParentId));
    }

    [Fact]
    public async Task DedSavePreflightReportsOnlyUnsupportedEntryData()
    {
        IFileWriter writer = new DedPlugin();
        var volume = new CatalogItem("volume", "Disc", CatalogItemKind.Media);
        var file = new CatalogItem("file", "song.mp3", CatalogItemKind.File)
        {
            ParentId = volume.Id,
            Size = 24,
            Properties = new SkyCD.SDK.Properties.PropertiesCollection { ["Description"] = "Live recording" }
        };

        Assert.Empty(await writer.AssessDataLossAsync("catalog.ded", new InMemoryCatalogRepository(new[] { volume, file })));

        var extraMetadata = file with
        {
            Status = "Checked",
            ContentsState = CatalogItemContentsState.Incomplete,
            Properties = new SkyCD.SDK.Properties.PropertiesCollection(new Dictionary<string, object?>(file.Properties)
            {
                ["Artist"] = "Quartet",
                ["DedCreatedFileTime"] = "132676141901234567"
            })
        };
        var looseFile = new CatalogItem("root", "loose.txt", CatalogItemKind.File);
        var loss = await writer.AssessDataLossAsync("catalog.ded",
            new InMemoryCatalogRepository(new[] { volume, extraMetadata, looseFile }));

        Assert.True(loss.Count == 5, string.Join(" | ", loss));
        Assert.All(loss, item => Assert.Equal(FileFormatDataLossCategories.Entries, item.Category));
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.Status && item.Sample == file.Name);
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.ContentsState && item.Sample == file.Name);
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.PropertyKeyPrefix + "Artist"
            && item.AffectedCount == 1 && item.Sample == file.Name);
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.PropertyKeyPrefix + "DedCreatedFileTime");
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.ParentId && item.Sample == looseFile.Name);
    }


    [Fact]
    public async Task DedWriterEmitsNativeVolumesAndKeepsRootEntries()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath("catalog.ded");
        var plugin = new DedPlugin();
        CatalogItem[] input =
        [
            new("volume", "Disc", CatalogItemKind.Media),
            new("volume-file", "disc.txt", CatalogItemKind.File) { ParentId = "volume", Size = 24 },
            new("folder", "Música", CatalogItemKind.Folder),
            new("child", "inside.txt", CatalogItemKind.File) { ParentId = "folder", Size = 1L << 33 },
            new("file", "root.txt", CatalogItemKind.File) { Size = 12 }
        ];

        await plugin.WriteAsync(path, new InMemoryCatalogRepository(input));

        var bytes = await File.ReadAllBytesAsync(path);
        var catalogOffset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x40));
        Assert.Equal("CATT", Encoding.ASCII.GetString(bytes, catalogOffset, 4));
        Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x0C)));
        for (var index = 0; index < 2; index++)
        {
            var volumeOffset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x50 + index * 4));
            Assert.Equal("IVED", Encoding.ASCII.GetString(bytes, volumeOffset + 0x1AC, 4));
        }

        using var imported = new InMemoryCatalogRepository();
        await plugin.ReadAsync(path, imported);
        var records = await imported.Items.GetAll().ToListAsync();
        var disc = Assert.Single(records, item => item.Name == "Disc");
        var catalog = Assert.Single(records, item => item.Name == "catalog");
        var folder = Assert.Single(records, item => item.Name == "Música");
        Assert.Equal(catalog.Id, folder.ParentId);
        Assert.Contains(records, item => item.Name == "disc.txt" && item.ParentId == disc.Id && item.Size == 24);
        Assert.Contains(records, item => item.Name == "root.txt" && item.ParentId == catalog.Id && item.Size == 12);
        Assert.Contains(records, item => item.Name == "inside.txt" && item.ParentId == folder.Id && item.Size == 1L << 33);
    }


    [Theory]
    [InlineData("roots.xml")]
    [InlineData("roots.csv")]
    [InlineData("roots.tsv")]
    [InlineData("roots.html")]
    public async Task RoundTripPreservesRootFilesAndFoldersWithoutAddingAVolume(string fileName)
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath(fileName);
        var plugin = GetPlugin(fileName);
        CatalogItem[] input =
        [
            new("folder", "Library", CatalogItemKind.Folder),
            new("child", "inside.txt", CatalogItemKind.File) { ParentId = "folder", Size = 24 },
            new("file", "root.txt", CatalogItemKind.File) { Size = 12 }
        ];

        await Assert.IsAssignableFrom<IFileWriter>(plugin).WriteAsync(path, new InMemoryCatalogRepository(input));
        using var result = await ReadFileAsync(plugin, path);
        var records = await result.Items.GetAll().ToListAsync();
        Assert.Equal(3, records.Count);
        var folder = Assert.Single(records, item => item.Name == "Library");
        Assert.Null(folder.ParentId);
        Assert.Equal(CatalogItemKind.Folder, folder.Kind);
        Assert.Contains(records, item => item.Name == "inside.txt" && item.ParentId == folder.Id);
        Assert.Contains(records, item => item.Name == "root.txt" && item.ParentId is null);
        Assert.DoesNotContain(records, item => item.Kind == CatalogItemKind.Media);
        if (result.Properties["importSummary"] is DiskExplorerImportSummary summary)
        {
            Assert.Equal(0, summary.Volumes);
            Assert.DoesNotContain(summary.Notes, note => note.Contains("Import is partial", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task DelimitedRootlessPathsCreateOnlyMissingParents()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath("missing-parent.csv");
        await File.WriteAllTextAsync(path,
            "VOLUME,PATH,ITEMTYPE,NAME,SIZE,DATE,TIME,TYPE,DESC\n" +
            ",Docs,File,a.txt,1,,,,\n" +
            ",Docs,File,b.txt,2,,,,\n");
        using var result = await ReadFileAsync(new DiskExplorerDelimitedPlugin(), path);
        var records = await result.Items.GetAll().ToListAsync();
        var folder = Assert.Single(records, item => item.Name == "Docs");
        Assert.Null(folder.ParentId);
        Assert.Equal(CatalogItemKind.Folder, folder.Kind);
        Assert.Equal(2, records.Count(item => item.ParentId == folder.Id));
        Assert.Equal(3, records.Count);
        Assert.DoesNotContain(records, item => item.Kind == CatalogItemKind.Media);
    }

    [Fact]
    public async Task DelimitedFullPathsDoNotTurnFileNamesIntoFolders()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath("full-paths.csv");
        await File.WriteAllTextAsync(path,
            "FULLPATH,ITEMTYPE,NAME,SIZE\n" +
            "root.txt,File,root.txt,1\n" +
            "Docs/inside.txt,File,inside.txt,2\n");
        using var result = await ReadFileAsync(new DiskExplorerDelimitedPlugin(), path);
        var records = await result.Items.GetAll().ToListAsync();
        Assert.Equal(3, records.Count);
        Assert.Contains(records, item => item.Name == "root.txt" && item.ParentId is null);
        var folder = Assert.Single(records, item => item.Name == "Docs");
        Assert.Null(folder.ParentId);
        Assert.Contains(records, item => item.Name == "inside.txt" && item.ParentId == folder.Id);
    }

    [Theory]
    [InlineData("case.csv", CatalogItemKind.Media)]
    [InlineData("case.tsv", CatalogItemKind.Media)]
    [InlineData("case.csv", CatalogItemKind.Folder)]
    [InlineData("case.tsv", CatalogItemKind.Folder)]
    public async Task DelimitedRoundTripPreservesCaseDistinctRoots(string fileName, CatalogItemKind rootKind)
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath(fileName);
        var plugin = GetPlugin(fileName);
        CatalogItem[] input =
        [
            new("first", "Library", rootKind),
            new("second", "LIbrary", rootKind),
            new("one", "x.txt", CatalogItemKind.File) { ParentId = "first", Size = 1 },
            new("two", "x.txt", CatalogItemKind.File) { ParentId = "second", Size = 2 }
        ];
        await Assert.IsAssignableFrom<IFileWriter>(plugin).WriteAsync(path, new InMemoryCatalogRepository(input));
        using var imported = await ReadFileAsync(plugin, path);
        var records = await imported.Items.GetAll().ToListAsync();
        Assert.Equal(4, records.Count);
        var first = Assert.Single(records, item => item.Name == "Library" && item.ParentId is null);
        var second = Assert.Single(records, item => item.Name == "LIbrary" && item.ParentId is null);
        Assert.Equal(rootKind, first.Kind);
        Assert.Equal(rootKind, second.Kind);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == first.Id && item.Size == 1);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == second.Id && item.Size == 2);
    }

    [Theory]
    [InlineData("nested.csv")]
    [InlineData("nested.tsv")]
    public async Task DelimitedRoundTripPreservesNestedFoldersDifferingOnlyByCase(string fileName)
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath(fileName);
        var plugin = GetPlugin(fileName);
        CatalogItem[] input =
        [
            new("first", "Library", CatalogItemKind.Folder),
            new("second", "LIbrary", CatalogItemKind.Folder) { ParentId = "first" },
            new("file", "x.txt", CatalogItemKind.File) { ParentId = "second" }
        ];
        await Assert.IsAssignableFrom<IFileWriter>(plugin).WriteAsync(path, new InMemoryCatalogRepository(input));
        using var imported = await ReadFileAsync(plugin, path);
        var records = await imported.Items.GetAll().ToListAsync();
        var first = Assert.Single(records, item => item.Name == "Library" && item.ParentId is null);
        var second = Assert.Single(records, item => item.Name == "LIbrary" && item.ParentId == first.Id);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == second.Id);
    }

    private static IFileReader GetPlugin(string name) => Path.GetExtension(name) switch
    {
        ".xml" => new DiskExplorerPlugin(new RecordingTranslationService()),
        ".csv" or ".tsv" => new DiskExplorerDelimitedPlugin(),
        ".html" => new DiskExplorerHtmlPlugin(),
        ".ded" => new DedPlugin(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static async Task<InMemoryCatalogRepository> ReadFileAsync(IFileReader plugin, string path)
    {
        using var source = File.OpenRead(path);
        Assert.True(Assert.IsAssignableFrom<IContentAwareFileFormatCapability>(plugin)
            .CanHandleContent(source, Path.GetFileName(path)));
        var catalog = new InMemoryCatalogRepository();
        await plugin.ReadAsync(path, catalog);
        return catalog;
    }
}
