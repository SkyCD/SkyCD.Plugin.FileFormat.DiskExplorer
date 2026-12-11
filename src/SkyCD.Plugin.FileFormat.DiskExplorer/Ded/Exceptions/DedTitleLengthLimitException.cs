namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedTitleLengthLimitException(object? byteCount)
    : DedModelException($"title exceeds {byteCount} Windows-1252 bytes.");
