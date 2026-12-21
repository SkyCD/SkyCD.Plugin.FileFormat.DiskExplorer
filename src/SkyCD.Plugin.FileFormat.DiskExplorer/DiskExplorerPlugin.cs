using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.DiskExplorer.Models;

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
using SkyCD.Plugin.FileFormat.DiskExplorer.Export;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;
using SkyCD.Plugin.FileFormat.DiskExplorer.Parsing;

namespace SkyCD.Plugin.FileFormat.DiskExplorer;

/// <summary>
/// File format capability plugin for Disk Explorer Professional XML reports
/// (read and write). Detection requires the exact <c>REPORT</c> root plus report
/// shape, so unrelated XML files sharing the .xml extension are never claimed.
/// </summary>
public sealed class DiskExplorerPlugin : IFileReaderCapability, IFileWriterCapability, IContentAwareFileFormatCapability
{
    public DiskExplorerPlugin(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(DiskExplorerPlugin).Assembly,
            "SkyCD.Plugin.FileFormat.DiskExplorer.Translations."));
    }

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "disk-explorer-xml-report",
            DisplayName: "Disk Explorer XML Report (*.xml)",
            Extensions: [".xml"],
            MimeTypes: ["text/xml", "application/xml", "application/vnd.diskexplorer.report+xml"],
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
    /// Inspects the stream content to verify it is a Disk Explorer XML report.
    /// Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead || !stream.CanSeek)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            return DiskExplorerRecognizer.IsDiskExplorerXml(stream);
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

    internal static async Task<DiskExplorerReportDocument> ReadDocumentAsync(
        string sourcePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = File.OpenRead(sourcePath);
        if (!DiskExplorerRecognizer.IsDiskExplorerXml(stream))
            throw new Exceptions.DiskExplorerUnsupportedSchemaException();

        stream.Position = 0;
        var parsed = await Task.Run(() => DiskExplorerParser.Parse(stream, cancellationToken), cancellationToken);
        return DiskExplorerHierarchyBuilder.Compose(parsed);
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
        DiskExplorerExporter.ExportAsync(stream, fileName, payload, null, cancellationToken);
}
