using System;
using SkyCD.SDK.Database.Catalog.Items;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Import;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;

using SkyCD.SDK.FileFormats.DataLoss;
using static SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Import.DedCatalogMapper;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Export;

internal static class DedProfessionalLossAssessment
{
    internal static async Task<FileFormatDataLossCollection> AssessAsync(string formatId, string fileName,
        IAsyncEnumerable<CatalogItem> records, CancellationToken cancellationToken)
    {
        var loss = new FileFormatDataLossCollection();
        var rows = await DiskExplorerRecordProjection.ToRowsAsync(CountRecords(records, loss, cancellationToken), cancellationToken);
        var database = DedCatalogMapper.ToDatabase(rows);
        var objectsById = database.Objects.ToDictionary(item => item.ObjectId);
        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = rows[index];
            var item = database.Objects[index];
            var properties = (Dictionary<string, object?>)record["properties"]!;
            var retained = RetainedProperties(properties, item);
            var lostCount = properties.LongCount(property => property.Value is not null && !retained.Contains(property.Key));
            if (lostCount > 0) loss.Add(FileFormatDataLossCategories.EntryProperties, lostCount);

            var hasParent = item.ParentId != 0;
            var parent = objectsById.GetValueOrDefault(item.ParentId);
            if ((item.Kind is not (DedObjectKind.Volume or DedObjectKind.Database) && !hasParent) ||
                parent?.Kind == DedObjectKind.Database || (record["parentId"] is not null && !hasParent))
            {
                loss.Add(FileFormatDataLossCategories.EntryParentIds);
            }

            var nativeKind = item.Kind switch
            {
                DedObjectKind.Volume => CatalogItemKind.Media,
                DedObjectKind.Folder or DedObjectKind.CategoryFolder => CatalogItemKind.Folder,
                _ => CatalogItemKind.File
            };
            if (item.Kind is DedObjectKind.Database or DedObjectKind.CategoryFolder || !string.Equals(record["kind"] as string, nativeKind.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                loss.Add(FileFormatDataLossCategories.EntryKinds);
            }
        }

        return loss;
    }

    private static async IAsyncEnumerable<CatalogItem> CountRecords(IAsyncEnumerable<CatalogItem> records,
        FileFormatDataLossCollection loss, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            if (!string.IsNullOrWhiteSpace(record.Status)) loss.Add(FileFormatDataLossCategories.EntryStatuses);
            if (record.ContentsState != CatalogItemContentsState.Known) loss.Add(FileFormatDataLossCategories.EntryContentsStates);
            yield return record;
        }
    }

    private static HashSet<string> RetainedProperties(IReadOnlyDictionary<string, object?> properties, DedCatalogObject item)
    {
        // The mapper regenerates these fields from the native tables.
        var retained = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ObjectIdProperty, ObjectKindProperty, KindCodeProperty, ParentIdProperty,
            FileCountProperty, FolderCountProperty, NameEncodingProperty,
            PathEncodingProperty, DescriptionEncodingProperty, TableSlotsProperty
        };

        if (item.Kind != DedObjectKind.Database)
        {
            retained.Add(ModifiedProperty);
            if (Equals(properties.GetValueOrDefault("Date"), DedFileTime.ToDateText(item.ModifiedFileTime)))
            {
                retained.Add("Date");
            }

            if (Equals(properties.GetValueOrDefault("Time"), DedFileTime.ToTimeText(item.ModifiedFileTime)))
            {
                retained.Add("Time");
            }
        }

        if (item.Kind == DedObjectKind.File)
        {
            retained.UnionWith([FlagsProperty, LogicalSizeProperty]);
            foreach (var key in new[] { "Description", "Comment" })
            {
                if (Equals(properties.GetValueOrDefault(key), item.Description.Value))
                {
                    retained.Add(key);
                }
            }

            if (item.Payloads is [{ RawKind: (uint)DedPayloadKind.Unknown }])
            {
                retained.Add(PayloadsProperty);
            }
        }
        else if (item.Kind == DedObjectKind.Database)
        {
            retained.Add(CreationTimeProperty);
        }
        else if (item.Kind == DedObjectKind.Volume)
        {
            retained.Add(AggregateSizeProperty);
        }
        else
        {
            retained.UnionWith([FlagsProperty, LogicalSizeProperty, AggregateSizeProperty]);
        }

        // Zero FILETIMEs and sizes are emitted as placeholders by the importer.
        if (item.CreatedFileTime == 0) retained.Add(CreatedProperty);
        if (item.AddedFileTime == 0) retained.Add(AddedProperty);
        if (item.Flags == 0) retained.Add(FlagsProperty);
        if (item.LogicalSize == 0) retained.Add(LogicalSizeProperty);
        if (item.AggregateSize == 0) retained.Add(AggregateSizeProperty);

        return retained;
    }

}
