using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html.Models;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Tests.Html;

public sealed class DiskExplorerHtmlRoundTripTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteReportPreservesInlineTimestampsAndReportsUnavailableThumbnails(bool provideThumbnailPath)
    {
        using var workspace = new TestWorkspace();
        var plugin = new DiskExplorerHtmlPlugin();
        var inputPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Html", "complete", "index.html");
        var original = await ReadReportAsync(plugin, inputPath);
        var originalVolume = Properties(original, "volume:Backup 2024");
        Assert.Equal("true", originalVolume["HasThumbnail"]);
        Assert.Equal("index/thumbs/t0000.png", originalVolume["ThumbnailFile"]);
        var thumbnailPath = Path.Combine(Path.GetDirectoryName(inputPath)!, (string)originalVolume["ThumbnailFile"]!);
        if (provideThumbnailPath)
        {
            originalVolume["ThumbnailFile"] = thumbnailPath;
        }

        var outputPath = workspace.GetPath("catalog.html");
        await using (var output = File.Create(outputPath))
        {
            var result = await plugin.WriteAsync(new FileFormatWriteRequest
            {
                Target = output,
                FileName = "catalog.html",
                FormatId = plugin.SupportedFormat.FormatId,
                Payload = original
            });
            Assert.True(result.Success, result.Error);
        }

        var reopened = await ReadReportAsync(plugin, outputPath);
        Assert.Equal(original.Select(row => (string)row["id"]!).Order(),
            reopened.Select(row => (string)row["id"]!).Order());
        var readme = Properties(reopened, "file:Backup 2024/readme.txt");
        Assert.Equal("2024-02-06", readme["Date"]);
        Assert.Equal("2024-02-06", readme["DateNormalized"]);
        Assert.Equal("11:31:00", readme["Time"]);
        Assert.Equal("11:31:00", readme["TimeNormalized"]);

        var reopenedVolume = Properties(reopened, "volume:Backup 2024");
        if (provideThumbnailPath)
        {
            Assert.Equal("true", reopenedVolume["HasThumbnail"]);
            Assert.Equal("catalog/thumbs/t0000.png", reopenedVolume["ThumbnailFile"]);
            Assert.Equal(await File.ReadAllBytesAsync(thumbnailPath),
                await File.ReadAllBytesAsync(workspace.GetPath("catalog/thumbs/t0000.png")));
        }
        else
        {
            Assert.DoesNotContain("HasThumbnail", reopenedVolume.Keys);
            Assert.Equal("true", reopenedVolume["ThumbnailOmitted"]);
            Assert.Contains("Thumbnail omitted from this report.", await File.ReadAllTextAsync(outputPath));
            Assert.Equal("Thumbnail omitted for 'Backup 2024'.",
                Assert.Single(reopened.Summary.Notes, note => note.Contains("Thumbnail omitted", StringComparison.Ordinal)));
        }
    }

    private static async Task<DiskExplorerHtmlReportDocument> ReadReportAsync(DiskExplorerHtmlPlugin plugin, string path)
    {
        await using var source = File.OpenRead(path);
        var result = await plugin.ReadAsync(new FileFormatReadRequest
        {
            Source = source,
            SourcePath = path,
            FormatId = plugin.SupportedFormat.FormatId
        });
        Assert.True(result.Success, result.Error);
        return Assert.IsType<DiskExplorerHtmlReportDocument>(result.Payload);
    }

    private static Dictionary<string, object?> Properties(DiskExplorerHtmlReportDocument document, string id) =>
        Assert.IsType<Dictionary<string, object?>>(Assert.Single(document, row => Equals(row["id"], id))["properties"]);
}
