namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedFieldByteCountOutOfRangeException(object? field, object? length)
    : DedCorruptException($"{field} of {length} bytes exceeds the record bounds.");
