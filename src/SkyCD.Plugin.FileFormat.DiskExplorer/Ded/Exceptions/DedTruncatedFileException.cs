namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedTruncatedFileException()
    : DedCorruptException("file ended unexpectedly.");
