namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedRowLimitException(object? maxRows)
    : DiskExplorerDelimitedMalformedException($"report exceeds the maximum supported row count of {maxRows}.");
