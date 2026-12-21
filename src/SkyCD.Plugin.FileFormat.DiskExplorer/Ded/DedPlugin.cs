using SkyCD.SDK.FileFormats.DataLoss;

using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;

using System.Runtime.CompilerServices;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Export;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Import;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Parsing;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded;

/// <summary>
/// File format capability for Disk Explorer Professional databases
/// (<c>.ded</c>). Reads map the typed object graph to host catalog rows and
/// writes emit the native Disk Explorer Professional 3 database layout.
/// </summary>
public sealed class DedPlugin : IFileReaderCapability, IFileWriterCapability, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "disk-explorer-ded",
            DisplayName: "Disk Explorer Professional Database",
            Extensions: [".ded"],
            MimeTypes: ["application/x-diskexplorer-database"],
            CanRead: true,
            CanWrite: true);

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var loss = await DedProfessionalLossAssessment.AssessAsync(SupportedFormat.FormatId, fileName, catalog.Items.GetAll(cancellationToken), cancellationToken);
        loss.Add(FileFormatDataLossCategories.CatalogMetadata, catalog.Properties.Count);
        return loss;
    }

    /// <summary>
    /// Claims a stream only when the file name carries the <c>.ded</c>
    /// extension and the content starts with a bounded, known-version DEDB
    /// header. Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(fileName)
            && !string.Equals(Path.GetExtension(fileName), ".ded", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return DedRecognizer.IsDiskExplorerDatabase(stream);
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

    internal static async Task<DedReportDocument> ReadDocumentAsync(
        string sourcePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = File.OpenRead(sourcePath);
        var database = await Task.Run(
            () => DedReader.Read(stream, options: null, cancellationToken: cancellationToken),
            cancellationToken);
        return DedCatalogMapper.BuildRows(database, Path.GetFileName(sourcePath));
    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        var rows = await DiskExplorerRecordProjection.ToRowsAsync(records, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var database = ResolveDatabase(rows, Path.GetFileName(destinationPath));
        var target = Path.GetFullPath(destinationPath);
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        var created = false;
        try
        {
            long length;
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                DedProfessionalWriter.Write(stream, database, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                length = stream.Length;
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, target);
            created = false;
            return length;
        }
        finally
        {
            if (created)
            {
                DedWriter.TryDelete(temporary);
            }
        }
    }

    internal static Task WritePayloadAsync(Stream stream, string fileName, object payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var database = ResolveDatabase(payload, fileName);
        return Task.Run(() => DedWriter.Write(stream, database, cancellationToken), cancellationToken);
    }

    private static DedDatabase ResolveDatabase(object? payload, string? fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName ?? string.Empty);

        if (payload is DedExportRequest request)
        {
            return BuildExport(request, stem);
        }

        if (payload is DedReportDocument document)
        {
            return document.Database;
        }

        if (payload is DedDatabase database)
        {
            return database;
        }

        var rows = CoerceRows(payload);
        return DedCatalogMapper.ToDatabase(rows, string.IsNullOrWhiteSpace(stem) ? null : stem);
    }

    private static DedDatabase BuildExport(DedExportRequest request, string? fileStem)
    {
        DedDatabase database;
        if (request.Database is not null)
        {
            database = request.VolumeIds is { Count: > 0 } volumeIds
                ? DedVolumeTransfer.SelectVolumes(request.Database, volumeIds, request.Options)
                : DedVolumeTransfer.Copy(request.Database, request.Options);
        }
        else if (request.Rows is not null)
        {
            database = DedCatalogMapper.ToDatabase(request.Rows, request.Title ?? fileStem);
        }
        else
        {
            throw new DedMissingExportSourceException();
        }

        if (request.ExistingDatabase is not null)
        {
            database = DedVolumeTransfer.Merge(request.ExistingDatabase, database);
        }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            database.Title = request.Title!;
        }
        else if (string.IsNullOrWhiteSpace(database.Title) && !string.IsNullOrWhiteSpace(fileStem))
        {
            database.Title = fileStem!;
        }

        return database;
    }

    private static IReadOnlyList<Dictionary<string, object?>> CoerceRows(object? payload)
    {
        if (payload is IReadOnlyList<Dictionary<string, object?>> rows)
        {
            return rows;
        }

        if (payload is IEnumerable<Dictionary<string, object?>> sequence)
        {
            return sequence.ToList();
        }

        if (payload is JsonElement { ValueKind: JsonValueKind.Array } array)
        {
            return array.EnumerateArray()
                .Select(element => element.ValueKind == JsonValueKind.Object
                    ? element.EnumerateObject().ToDictionary(
                        property => property.Name,
                        property => (object?)property.Value.Clone(),
                        StringComparer.OrdinalIgnoreCase)
                    : throw new DedInvalidJsonRowException())
                .ToList();
        }

        throw new DedUnsupportedWritePayloadException();
    }
}
