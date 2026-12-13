using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Parsing;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Export;

/// <summary>Writes the native volume, file, and directory tables used by Disk Explorer Professional 3.</summary>
internal static class DedProfessionalWriter
{
    private const int VolumeHeaderSize = 0x1A08; // Includes default volume metadata before the tree.
    private const uint DirectoryAttribute = 0x10;
    private const uint ArchiveAttribute = 0x8000;

    internal static void Write(Stream target, DedDatabase database, CancellationToken cancellationToken)
    {
        var children = database.Objects.ToLookup(item => item.ParentId);
        var roots = children[0].SelectMany(item => item.Kind == DedObjectKind.Database
            ? children[item.ObjectId] : [item]).ToArray();
        var volumes = roots.Where(item => item.Kind == DedObjectKind.Volume).ToList();
        var looseEntries = roots.Where(item => item.Kind != DedObjectKind.Volume).ToArray();
        if (looseEntries.Length > 0)
        {
            var title = DedText.FromString(database.Title);
            volumes.Add(new DedCatalogObject
            {
                Kind = DedObjectKind.Volume,
                Name = title.Encoding == DedStringEncoding.Windows1252 && !string.IsNullOrWhiteSpace(title.Value)
                    && title.Value.Length < 0x144 && !title.Value.Contains('\0')
                    ? title : DedText.FromAnsi("Catalog")
            });
        }

        var slots = Math.Max(DedFormat.InitialTableSlots, volumes.Count);
        using var writer = new BinaryWriter(target, System.Text.Encoding.UTF8, leaveOpen: true);
        target.Position = DedFormat.HeaderSize + (long)slots * sizeof(uint);
        var offsets = new List<uint>(volumes.Count);
        var written = new HashSet<ulong>();
        foreach (var volume in volumes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            offsets.Add(WriteVolume(writer, volume, volume.ObjectId == 0 ? looseEntries : children[volume.ObjectId],
                children, written, cancellationToken));
        }

        if (database.Objects.Any(item => item.Kind != DedObjectKind.Database && !written.Contains(item.ObjectId)))
        {
            throw new DedUnsupportedProfessionalExportException("unreachable entries");
        }

        var catalogOffset = Position(writer);
        writer.Write("CATT"u8);
        writer.Write(1u);
        writer.Write(4u);
        writer.Write(0u);
        _ = Position(writer);

        target.Position = 0;
        writer.Write(DedFormat.Magic);
        writer.Write(DedFormat.CurrentVersion);
        writer.Write((uint)slots);
        writer.Write((uint)volumes.Count);
        writer.Write(0u);
        writer.Write(database.CreationFileTime);
        target.Position = DedProfessionalReader.CatalogTablePointerOffset;
        writer.Write(catalogOffset);
        target.Position = DedFormat.HeaderSize;
        foreach (var offset in offsets)
        {
            writer.Write(offset);
        }

        target.Position = target.Length;
    }

    private static uint WriteVolume(BinaryWriter writer, DedCatalogObject volume, IEnumerable<DedCatalogObject> entries,
        ILookup<ulong, DedCatalogObject> children, HashSet<ulong> written, CancellationToken cancellationToken)
    {
        written.Add(volume.ObjectId);
        var fileStart = Position(writer);
        uint fileCount = 0;
        uint folderCount = 0;
        ulong size = 0;
        using var tree = new MemoryStream();
        using var directories = new BinaryWriter(tree);
        var pending = new Stack<(DedCatalogObject? Directory, IEnumerable<DedCatalogObject> Entries)>();
        pending.Push((volume, entries));
        while (pending.TryPop(out var branch))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (branch.Directory is null)
            {
                directories.Write(0u);
                continue;
            }

            var directory = branch.Directory;
            var isRoot = ReferenceEquals(directory, volume);
            var fileOffset = Position(writer) - fileStart;
            uint directFiles = 0;
            var subdirectories = new List<DedCatalogObject>();
            foreach (var entry in branch.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!written.Add(entry.ObjectId))
                {
                    throw new DedObjectGraphCycleException();
                }

                switch (entry.Kind)
                {
                    case DedObjectKind.File:
                        WriteFile(writer, entry);
                        directFiles++;
                        size = checked(size + entry.LogicalSize);
                        break;
                    case DedObjectKind.Folder:
                    case DedObjectKind.Archive:
                    case DedObjectKind.CategoryFolder:
                        subdirectories.Add(entry);
                        break;
                    default:
                        throw new DedUnsupportedProfessionalExportException(entry.Kind.ToString());
                }
            }

            fileCount += directFiles;
            folderCount += (uint)subdirectories.Count;
            directories.Write(1u);
            WriteName(directories, isRoot ? "Root" : directory.Name.Value);
            var attributes = directory.Flags | DirectoryAttribute;
            if (directory.Kind == DedObjectKind.Archive)
            {
                attributes |= ArchiveAttribute;
            }

            directories.Write(isRoot ? 0u : attributes);
            directories.Write(isRoot ? 0ul : directory.ModifiedFileTime);
            directories.Write(isRoot ? 0ul : Math.Max(directory.AggregateSize, directory.LogicalSize));
            directories.Write(fileOffset);
            directories.Write(directFiles);

            pending.Push((null, []));
            for (var index = subdirectories.Count - 1; index >= 0; index--)
            {
                var child = subdirectories[index];
                pending.Push((child, children[child.ObjectId]));
            }
        }

        directories.Write(0u);
        var volumeStart = Position(writer);
        var name = Encode(volume.Name.IsEmpty ? "Volume" : volume.Name.Value, "volume name");
        if (name.Length >= 0x144 || name.AsSpan().Contains((byte)0))
        {
            throw new DedUnsupportedProfessionalExportException("volume name");
        }

        var header = new byte[VolumeHeaderSize];
        name.CopyTo(header, 0);
        using var headerStream = new MemoryStream(header);
        using var volumeHeader = new BinaryWriter(headerStream);
        headerStream.Position = 0x144;
        volumeHeader.Write(fileStart);
        volumeHeader.Write(volumeStart - fileStart);
        volumeHeader.Write(checked(volumeStart - fileStart + VolumeHeaderSize + (uint)tree.Length));
        volumeHeader.Write(fileCount);
        volumeHeader.Write(folderCount);
        headerStream.Position = 0x174;
        volumeHeader.Write(Math.Max(size, volume.AggregateSize));
        headerStream.Position = 0x19C;
        volumeHeader.Write(volume.ModifiedFileTime);
        headerStream.Position = 0x1AC;
        volumeHeader.Write("IVED"u8);
        volumeHeader.Write(0x205u);
        volumeHeader.Write((uint)VolumeHeaderSize);
        volumeHeader.Write(folderCount);
        volumeHeader.Write(0u);
        // Four empty 259-byte text fields follow the fixed volume header.
        for (var index = 0; index < 4; index++)
        {
            volumeHeader.Write((ushort)259);
            headerStream.Position += 259;
        }

        // Leave the user, computer, label, and source path empty for synthetic volumes.
        headerStream.Position += 4 * sizeof(ushort);
        volumeHeader.Write((byte)0x80);
        volumeHeader.Write((ushort)0x2800);
        writer.Write(header);
        tree.WriteTo(writer.BaseStream);
        return volumeStart;
    }

    private static void WriteFile(BinaryWriter writer, DedCatalogObject file)
    {
        writer.Write((byte)0x25);
        WriteName(writer, file.Name.Value);
        writer.Write(file.Flags);
        writer.Write(file.ModifiedFileTime);
        writer.Write(file.LogicalSize);
        var description = Encode(file.Description.Value, "file description");
        writer.Write(description.Length);
        writer.Write(description);
        var metadata = file.Payloads.FirstOrDefault(payload => payload.RawKind == (uint)DedPayloadKind.Unknown)?.Data ?? [];
        writer.Write(metadata.Length);
        writer.Write(metadata);
    }

    private static void WriteName(BinaryWriter writer, string name)
    {
        var bytes = Encode(name, "entry name");
        if (bytes.Length > ushort.MaxValue || bytes.AsSpan().Contains((byte)0))
        {
            throw new DedUnsupportedProfessionalExportException("entry name");
        }

        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }

    private static byte[] Encode(string value, string field) => DedTextCodec.Encode(DedText.FromAnsi(value), field);

    private static uint Position(BinaryWriter writer) => writer.BaseStream.Position <= DedFormat.MaximumFileSize
        ? (uint)writer.BaseStream.Position : throw new DedFileAddressLimitException();
}
