using System;
using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Models;
using SkyCD.Text.Encodings;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Parsing;

/// <summary>Reads the volume and directory layout used by Disk Explorer Professional 3.</summary>
internal static class DedProfessionalReader
{
    internal const int CatalogTablePointerOffset = 0x40;
    private const int VolumeFolderMetadataOffset = 0x144;
    private const int VolumeSignatureOffset = 0x1AC;
    private const uint VolumeVersion = 0x205;
    private const int MinimumFileRecordSize = 24;
    private const uint ArchiveAttribute = 0x8000;

    internal static DedDatabase Read(byte[] buffer, DedDatabase database, IReadOnlyList<uint> volumeOffsets,
        int catalogTableOffset, DedReadOptions options, CancellationToken cancellationToken)
    {
        foreach (var volumeOffset in volumeOffsets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((ulong)volumeOffset + VolumeSignatureOffset + 12 > (ulong)catalogTableOffset)
            {
                throw new DedInvalidProfessionalStructureException("volume extent");
            }

            var start = (int)volumeOffset;
            var volumeSignature = buffer.AsSpan(start + VolumeSignatureOffset, 4);
            if (!volumeSignature.SequenceEqual("IVED"u8))
            {
                throw new DedInvalidProfessionalStructureException("volume signature");
            }

            var metadata = new DedByteCursor(buffer, options, start + VolumeFolderMetadataOffset, catalogTableOffset);
            var fileStart = metadata.ReadUInt32("volume file-table offset");
            metadata.Skip(12, "volume header fields");
            var fileCount = metadata.ReadUInt32("volume file count");
            var folderCount = metadata.ReadUInt32("volume folder count");
            metadata.Skip(32, "volume capacity fields");
            var size = metadata.ReadUInt64("volume aggregate size");
            metadata.Skip(24, "volume aggregate fields");
            var modified = metadata.ReadUInt64("volume modification time");
            metadata.Skip(12, "remaining volume fields");
            if (metadata.ReadUInt32("volume version") != VolumeVersion)
            {
                throw new DedInvalidProfessionalStructureException("volume version");
            }

            var rootRelativeOffset = metadata.ReadUInt32("directory tree offset");
            var rootStart = (ulong)volumeOffset + rootRelativeOffset;
            var tableEnd = (ulong)DedFormat.HeaderSize + (ulong)database.TableSlotCount * 4;
            if (fileStart < tableEnd || fileStart > volumeOffset
                || rootRelativeOffset < VolumeSignatureOffset + 12 || rootStart >= (ulong)catalogTableOffset)
            {
                throw new DedInvalidProfessionalStructureException("volume section offset");
            }

            var volumeNameBytes = buffer.AsSpan(start, VolumeFolderMetadataOffset);
            var terminator = volumeNameBytes.IndexOf((byte)0);
            if (terminator <= 0 || terminator > options.MaxStringBytes)
            {
                throw new DedInvalidProfessionalStructureException("volume name");
            }

            var volume = AddObject(database, null, DedObjectKind.Volume,
                DecodeName(volumeNameBytes[..terminator]), options);
            volume.FileCount = fileCount;
            volume.FolderCount = folderCount;
            volume.AggregateSize = size;
            volume.ModifiedFileTime = modified;

            ReadTree(buffer, database, volume, (int)rootStart, catalogTableOffset, (int)fileStart, start,
                options, cancellationToken);
        }

        return database;
    }

    private static void ReadTree(byte[] buffer, DedDatabase database, DedCatalogObject volume,
        int treeStart, int treeEnd, int fileStart, int fileEnd, DedReadOptions options,
        CancellationToken cancellationToken)
    {
        var directories = new DedByteCursor(buffer, options, treeStart, treeEnd);
        var parents = new Stack<DedCatalogObject>();
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var token = directories.ReadUInt32("directory token");
            if (token == 0 && parents.Count > 0)
            {
                parents.Pop();
                continue;
            }

            if (token != 1)
            {
                throw new DedInvalidProfessionalStructureException("directory token");
            }

            var name = ReadName(directories, options);
            var attributes = directories.ReadUInt32("directory attributes");
            var modified = directories.ReadUInt64("directory modification time");
            var size = directories.ReadUInt64("directory size");
            var relativeOffset = directories.ReadUInt32("directory file offset");
            var fileCount = directories.ReadUInt32("directory file count");

            // The first record represents the volume root, which already has its own catalog row.
            if (parents.TryPeek(out var parent))
            {
                var kind = (attributes & ArchiveAttribute) != 0 ? DedObjectKind.Archive : DedObjectKind.Folder;
                var directory = AddObject(database, parent, kind, name, options);
                directory.Flags = attributes;
                directory.ModifiedFileTime = modified;
                directory.LogicalSize = size;
                directory.AggregateSize = size;
                directory.FileCount = fileCount;
                parent.FolderCount += parent.Kind == DedObjectKind.Volume ? 0u : 1u;
                parents.Push(directory);
            }
            else
            {
                parents.Push(volume);
            }

            ReadFiles(buffer, database, parents.Peek(), fileStart, fileEnd,
                relativeOffset, fileCount, options, cancellationToken);
        }
        while (parents.Count != 0);
    }

    private static void ReadFiles(byte[] buffer, DedDatabase database, DedCatalogObject parent,
        int start, int end, uint relativeOffset, uint count, DedReadOptions options,
        CancellationToken cancellationToken)
    {
        var offset = (ulong)start + relativeOffset;
        if (offset > (ulong)end || (ulong)count * MinimumFileRecordSize > (ulong)end - offset)
        {
            throw new DedInvalidProfessionalStructureException("file table extent");
        }

        var cursor = new DedByteCursor(buffer, options, (int)offset, end);
        for (var index = 0u; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var recordStart = cursor.Position;
            var descriptor = cursor.ReadByte("file descriptor");
            var name = ReadName(cursor, options);
            var attributes = cursor.ReadUInt32("file attributes");
            var modified = cursor.ReadUInt64("file modification time");
            var size = descriptor switch
            {
                0x22 => cursor.ReadByte("file size"),
                0x23 => cursor.ReadUInt16("file size"),
                0x24 => cursor.ReadUInt32("file size"),
                0x25 => cursor.ReadUInt64("file size"),
                _ => throw new DedInvalidProfessionalStructureException("file descriptor")
            };
            var descriptionLength = cursor.ReadLength("file description", options.MaxStringBytes);
            var description = DecodeName(cursor.ReadBytes(descriptionLength, "file description"));
            var payloadLength = cursor.ReadPayloadLength("file metadata");

            var recordLength = (long)cursor.Position - recordStart + payloadLength;
            if (recordLength > options.MaxRecordBytes)
            {
                throw new DedLimitExceededException("object record size", (ulong)recordLength);
            }

            var file = AddObject(database, parent, DedObjectKind.File, name, options);
            file.Flags = attributes;
            file.ModifiedFileTime = modified;
            file.LogicalSize = size;
            file.Description = description;
            if (payloadLength != 0)
            {
                file.Payloads.Add(new DedPayload(DedPayloadKind.Unknown, cursor.ReadBytes(payloadLength, "file metadata")));
            }
        }
    }

    private static DedCatalogObject AddObject(DedDatabase database, DedCatalogObject? parent, DedObjectKind kind,
        DedText name, DedReadOptions options)
    {
        if (database.Objects.Count >= options.MaxObjects)
        {
            throw new DedLimitExceededException("object count", (ulong)database.Objects.Count + 1);
        }

        var item = new DedCatalogObject
        {
            ObjectId = (ulong)database.Objects.Count + 1,
            ParentId = parent?.ObjectId ?? 0,
            Kind = kind,
            Name = name
        };
        database.Objects.Add(item);
        parent?.ChildIds.Add(item.ObjectId);
        return item;
    }

    private static DedText ReadName(DedByteCursor cursor, DedReadOptions options)
    {
        var length = cursor.ReadUInt16("name length");
        if (length > options.MaxStringBytes)
        {
            throw new DedLimitExceededException("name length", length);
        }

        return DecodeName(cursor.ReadBytes(length, "name"));
    }

    private static DedText DecodeName(ReadOnlySpan<byte> bytes) =>
        DedText.FromAnsi(LegacyEncoding.Windows1252.GetString(bytes));
}
