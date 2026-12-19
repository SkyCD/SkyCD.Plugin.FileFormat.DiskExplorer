using SkyCD.SDK.Services;
using SkyCD.SDK.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Models;
using SkyCD.SDK.Capabilities.Catalog;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Export;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Parsing;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited;

/// <summary>
/// File format capability plugin for the Disk Explorer Professional
/// delimited-text ("Special Export") profile (read and write). Ambiguous
/// dialects are rejected with actionable diagnostics instead of being
/// guessed; unknown columns import as extension metadata.
/// </summary>
public sealed class DiskExplorerDelimitedPlugin : IFileReader, IFileWriter, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "disk-explorer-delimited",
            DisplayName: "Disk Explorer Delimited Text (*.tsv, *.csv)",
            Extensions: [".tsv", ".csv", ".txt"],
            MimeTypes: ["text/tab-separated-values", "text/csv", "text/plain"],
            CanRead: true,
            CanWrite: true);

    public Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default) =>
        DiskExplorerRecordProjection.AssessDataLossAsync(SupportedFormat.FormatId, fileName, catalog.Items.GetAll(cancellationToken), cancellationToken);

    /// <summary>
    /// Inspects the stream content to verify it is a Disk Explorer
    /// delimited-text report. Preserves the stream position.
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
            return stream.CanSeek && DiskExplorerDelimitedRecognizer.IsDiskExplorerDelimited(stream);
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
        if (!DiskExplorerDelimitedRecognizer.IsDiskExplorerDelimited(stream))
            throw new Exceptions.DiskExplorerDelimitedSignatureMismatchException();

        stream.Position = 0;
        var import = await Task.Run(
            () => DiskExplorerDelimitedParser.Parse(stream, Path.GetFileName(sourcePath), cancellationToken),
            cancellationToken);
        var document = DiskExplorerHierarchyBuilder.Compose(import.Result);
        if (import.IsPartial)
        {
            document.Summary.Notes.Add(
                "Import is partial: some hierarchy was inferred or lacked explicit parent information.");
        }

        return document;
    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        var rows = await DiskExplorerRecordProjection.ToRowsAsync(records, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var request = new Models.DiskExplorerDelimitedExportRequest
        {
            Rows = rows,
            Separator = string.Equals(Path.GetExtension(destinationPath), ".tsv", StringComparison.OrdinalIgnoreCase)
                ? '\t' : ','
        };
        await WritePayloadAsync(stream, Path.GetFileName(destinationPath), request, cancellationToken);
        await stream.FlushAsync(cancellationToken);
        return stream.Length;
    }

    internal static Task WritePayloadAsync(Stream stream, string fileName, object payload,
        CancellationToken cancellationToken = default) =>
        DiskExplorerDelimitedExporter.ExportAsync(stream, fileName, payload, null, cancellationToken);
}
