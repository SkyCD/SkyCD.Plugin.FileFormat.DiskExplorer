namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedUnterminatedQuoteException(object? startRow)
    : DiskExplorerDelimitedMalformedException($"row {startRow} has an unterminated quoted field.");
