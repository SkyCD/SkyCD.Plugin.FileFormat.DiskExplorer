namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedFieldLengthLimitException(object? rowNumber, object? maxFieldChars)
    : DiskExplorerDelimitedMalformedException($"row {rowNumber} field exceeds the maximum supported length of {maxFieldChars} characters.");
