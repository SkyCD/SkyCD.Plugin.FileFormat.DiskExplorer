namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedAmbiguousSeparatorException()
    : DiskExplorerDelimitedAmbiguousException("several separators fit the header; save with .tsv for tab or .csv for comma, or use an unambiguous dialect.");
