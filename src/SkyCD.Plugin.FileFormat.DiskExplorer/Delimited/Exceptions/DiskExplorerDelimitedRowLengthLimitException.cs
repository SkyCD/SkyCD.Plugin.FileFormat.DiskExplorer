namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedRowLengthLimitException(object? startRow, object? maxRowChars)
    : DiskExplorerDelimitedMalformedException($"row {startRow} exceeds the maximum supported length of {maxRowChars} characters.");
