namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedMissingHeaderException()
    : DiskExplorerDelimitedAmbiguousException("no header row with recognized column labels found for separators comma, tab, semicolon, or pipe. " +
        "Expected labels such as NAME, SIZE, DATE, TIME, TYPE, DESC, PATH, VOLUME, ITEMTYPE.");
