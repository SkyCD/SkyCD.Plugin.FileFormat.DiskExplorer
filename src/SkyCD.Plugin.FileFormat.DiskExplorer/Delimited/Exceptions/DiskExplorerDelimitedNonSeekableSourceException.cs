namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedNonSeekableSourceException()
    : DiskExplorerDelimitedMalformedException("source stream must be seekable for encoding detection.");
