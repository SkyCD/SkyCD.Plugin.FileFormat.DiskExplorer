namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerXmlDepthLimitException(object? maxDepth)
    : DiskExplorerMalformedDocumentException($"Disk Explorer XML report nesting exceeds the maximum supported depth of {maxDepth}.");
