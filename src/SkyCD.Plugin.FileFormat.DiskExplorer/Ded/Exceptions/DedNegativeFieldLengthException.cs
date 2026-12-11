namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedNegativeFieldLengthException(object? field)
    : DedCorruptException($"{field} has a negative length.");
