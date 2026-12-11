namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerUnsupportedWritePayloadException()
    : DiskExplorerMalformedDocumentException("Export payload must be catalog rows or a JSON array of objects.");
