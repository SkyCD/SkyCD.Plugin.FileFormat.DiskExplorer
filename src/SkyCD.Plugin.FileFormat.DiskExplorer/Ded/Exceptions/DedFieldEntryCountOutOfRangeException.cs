namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedFieldEntryCountOutOfRangeException(object? field, object? count)
    : DedCorruptException($"{field} of {count} entries exceeds the record bounds.");
