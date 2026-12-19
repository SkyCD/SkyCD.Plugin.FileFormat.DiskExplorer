using System;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Import;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Import;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using static SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Import.DedCatalogMapper;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Export;

internal static class DedProfessionalLossAssessment
{
    internal static async Task<IReadOnlyList<FileFormatDataLossItem>> AssessAsync(string formatId, string fileName,
        IAsyncEnumerable<CatalogItem> records, CancellationToken cancellationToken)
    {
        var snapshot = await records.ToListAsync(cancellationToken);
        var rows = await DiskExplorerRecordProjection.ToRowsAsync(snapshot.ToAsyncEnumerable(), cancellationToken);
        var database = DedCatalogMapper.ToDatabase(rows);
        var objectsById = database.Objects.ToDictionary(item => item.ObjectId);
        var entries = new List<FileFormatDataLossEntry>(snapshot.Count);
        var reparented = new List<string>();
        var changedKinds = new List<string>();
        var incompleteContents = new List<string>();
        for (var index = 0; index < snapshot.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = snapshot[index];
            var item = database.Objects[index];
            var retained = RetainedProperties(record, item);
            var lost = record.Properties.Where(property => property.Value is not null && !retained.Contains(property.Key))
                .ToDictionary(property => property.Key, _ => (string?)null, StringComparer.OrdinalIgnoreCase);
            entries.Add(new FileFormatDataLossEntry(record.Id, record.ParentId, record.Name,
                record.Kind.ToString(), record.Size, record.Status, lost));
            if (record.ContentsState != CatalogItemContentsState.Known)
            {
                incompleteContents.Add(record.Name);
            }

            var hasParent = item.ParentId != 0;
            var parent = objectsById.GetValueOrDefault(item.ParentId);
            if ((item.Kind is not (DedObjectKind.Volume or DedObjectKind.Database) && !hasParent) ||
                parent?.Kind == DedObjectKind.Database || (record.ParentId is not null && !hasParent))
            {
                reparented.Add(record.Name);
            }

            var nativeKind = item.Kind switch
            {
                DedObjectKind.Volume => CatalogItemKind.Media,
                DedObjectKind.Folder or DedObjectKind.CategoryFolder => CatalogItemKind.Folder,
                _ => CatalogItemKind.File
            };
            if (item.Kind is DedObjectKind.Database or DedObjectKind.CategoryFolder || record.Kind != nativeKind)
            {
                changedKinds.Add(record.Name);
            }
        }

        var loss = FileFormatDataLossAssessmentBuilder.AssessEntries(
            new FileFormatDataLossRequest(formatId, fileName, entries, [], "en"),
            FileFormatEntryFieldSupport.Id | FileFormatEntryFieldSupport.ParentId |
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size).ToList();
        AddLoss(loss, FileFormatDataLossFields.ParentId, reparented);
        AddLoss(loss, FileFormatDataLossFields.Kind, changedKinds);
        AddLoss(loss, FileFormatDataLossFields.ContentsState, incompleteContents);
        return loss;
    }

    private static HashSet<string> RetainedProperties(CatalogItem record, DedCatalogObject item)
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
            if (Equals(record.Properties.GetValueOrDefault("Date"), DedFileTime.ToDateText(item.ModifiedFileTime)))
            {
                retained.Add("Date");
            }

            if (Equals(record.Properties.GetValueOrDefault("Time"), DedFileTime.ToTimeText(item.ModifiedFileTime)))
            {
                retained.Add("Time");
            }
        }

        if (item.Kind == DedObjectKind.File)
        {
            retained.UnionWith([FlagsProperty, LogicalSizeProperty]);
            foreach (var key in new[] { "Description", "Comment" })
            {
                if (Equals(record.Properties.GetValueOrDefault(key), item.Description.Value))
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

    private static void AddLoss(List<FileFormatDataLossItem> loss, string field, List<string> names)
    {
        if (names.Count > 0)
        {
            loss.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries,
                field, names.Count, string.Join(", ", names.Take(3))));
        }
    }
}
