namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedFieldOutsideRecordException(object? field)
    : DedCorruptException($"{field} extends beyond the object record.");
