namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerInvalidJsonRowException()
    : DiskExplorerMalformedDocumentException("JSON array items must be objects.");
