namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedUnexpectedFieldCountException(object? rowNumber, object? count, object? count3)
    : DiskExplorerDelimitedMalformedException($"row {rowNumber} has {count} fields, expected {count3}.");
