namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedTruncatedHeaderException()
    : DedCorruptException("file is shorter than the fixed header.");
