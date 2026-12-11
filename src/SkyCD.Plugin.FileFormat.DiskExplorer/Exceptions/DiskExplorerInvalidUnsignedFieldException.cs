namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerInvalidUnsignedFieldException(object? numeric, object? text)
    : DiskExplorerMalformedDocumentException($"ITEM field '{numeric}' is not an unsigned decimal number: '{text}'.");
