namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedUnexpectedObjectBytesException(object? remaining)
    : DedCorruptException($"object record has {remaining} unexpected trailing bytes.");
