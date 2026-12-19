using System;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Import;

internal static class DiskExplorerRecordProjection
{
    public static CatalogItem FromRow(Dictionary<string, object?> row) =>
        new((string)row["id"]!, (string)row["name"]!,
            Enum.Parse<CatalogItemKind>((string)(row.GetValueOrDefault("kind") ?? row["type"])!, ignoreCase: true))
        {
            ParentId = (string?)row["parentId"],
            Size = ReadSize(row.GetValueOrDefault("sizeBytes") ?? row.GetValueOrDefault("size")),
            ChildrenCount = ReadSize(row.GetValueOrDefault("childrenCount")),
            Properties = new SkyCD.SDK.Properties.PropertiesCollection((IReadOnlyDictionary<string, object?>)row["properties"]!)
        };

    private static long ReadSize(object? value)
    {
        if (value is string text && ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size))
            return (long)Math.Min(size, (ulong)long.MaxValue);

        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    public static async Task<IReadOnlyList<Dictionary<string, object?>>> ToRowsAsync(
        IAsyncEnumerable<CatalogItem> records, CancellationToken cancellationToken)
    {
        var rows = new List<Dictionary<string, object?>>();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            rows.Add(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["id"] = record.Id,
                ["nodeId"] = record.Id,
                ["parentId"] = record.ParentId,
                ["kind"] = record.Kind.ToString().ToLowerInvariant(),
                ["type"] = record.Kind.ToString().ToLowerInvariant(),
                ["name"] = record.Name,
                ["size"] = record.Size,
                ["sizeBytes"] = record.Size,
                ["childrenCount"] = record.ChildrenCount,
                ["properties"] = new Dictionary<string, object?>(record.Properties, StringComparer.OrdinalIgnoreCase)
            });
        }
        return rows;
    }

    public static async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string formatId, string fileName,
        IAsyncEnumerable<CatalogItem> records, CancellationToken cancellationToken)
    {
        var entries = await records.Select(static record => new FileFormatDataLossEntry(
            record.Id, record.ParentId, record.Name, record.Kind.ToString(), record.Size, record.Status,
            record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null)))
            .ToArrayAsync(cancellationToken);
        return FileFormatDataLossAssessmentBuilder.AssessEntries(
            new FileFormatDataLossRequest(formatId, fileName, entries, [], "en"),
            FileFormatEntryFieldSupport.ParentId | FileFormatEntryFieldSupport.Kind |
            FileFormatEntryFieldSupport.Size | FileFormatEntryFieldSupport.Properties);
    }
}
