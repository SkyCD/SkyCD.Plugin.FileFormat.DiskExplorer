using SkyCD.SDK.FileFormats.DataLoss;

using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;

using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html.Export;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html.Parsing;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html;

/// <summary>
/// File format capability plugin for Disk Explorer Professional HTML reports
/// (read and write). Detection requires report-shaped markup so unrelated HTML
/// files sharing the .htm/.html extension are never claimed.
/// </summary>
public sealed class DiskExplorerHtmlPlugin : IFileReaderCapability, IFileWriterCapability, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "disk-explorer-html-report",
            DisplayName: "Disk Explorer HTML Report (*.htm, *.html)",
            Extensions: [".htm", ".html"],
            MimeTypes: ["text/html"],
            CanRead: true,
            CanWrite: true);

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var loss = await DiskExplorerRecordProjection.AssessDataLossAsync(SupportedFormat.FormatId, fileName, catalog.Items.GetAll(cancellationToken), cancellationToken);
        loss.Add(FileFormatDataLossCategories.CatalogMetadata, catalog.Properties.Count);
        return loss;
    }

    /// <summary>
    /// Inspects the stream content to verify it is a Disk Explorer HTML report.
    /// Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            return DiskExplorerHtmlRecognizer.IsDiskExplorerHtml(stream);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (initialPosition >= 0 && stream.CanSeek)
            {
                stream.Position = initialPosition;
            }
        }
    }

    public async Task ReadAsync(string sourcePath, ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);
        await catalog.Items.ReplaceAsync(ReadRecordsAsync(sourcePath, metadata, cancellationToken), cancellationToken);
        foreach (var (name, value) in metadata)
        {
            catalog.Properties[name] = value;
        }
    }

    private static async IAsyncEnumerable<CatalogItem> ReadRecordsAsync(
        string sourcePath, Dictionary<string, object?> metadata, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var document = await ReadDocumentAsync(sourcePath, cancellationToken);
        metadata["importSummary"] = document.Summary;
        foreach (var row in document.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return DiskExplorerRecordProjection.FromRow(row);
        }
    }

    internal static async Task<DiskExplorerHtmlReportDocument> ReadDocumentAsync(
        string sourcePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = File.OpenRead(sourcePath);
        if (!DiskExplorerHtmlRecognizer.IsDiskExplorerHtml(stream))
            throw new Exceptions.DiskExplorerHtmlUnsupportedSchemaException();

        stream.Position = 0;
        return await Task.Run(
            () => DiskExplorerHtmlReader.Parse(stream, sourcePath, null, cancellationToken),
            cancellationToken);
    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        var rows = await DiskExplorerRecordProjection.ToRowsAsync(records, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await WritePayloadAsync(stream, Path.GetFileName(destinationPath), rows, cancellationToken);
        await stream.FlushAsync(cancellationToken);
        return stream.Length;
    }

    internal static Task WritePayloadAsync(Stream stream, string fileName, object payload,
        CancellationToken cancellationToken = default) =>
        DiskExplorerHtmlExporter.ExportAsync(stream, fileName, payload, null, cancellationToken);
}
