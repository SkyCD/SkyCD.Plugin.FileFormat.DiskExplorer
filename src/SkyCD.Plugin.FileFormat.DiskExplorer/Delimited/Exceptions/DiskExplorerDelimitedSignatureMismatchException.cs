namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedSignatureMismatchException()
    : DiskExplorerDelimitedAmbiguousException("content was not recognized as a Disk Explorer delimited-text report: no header row with known column labels found.");
