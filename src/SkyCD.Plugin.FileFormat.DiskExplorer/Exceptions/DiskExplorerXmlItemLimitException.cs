namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerXmlItemLimitException(object? maxItems)
    : DiskExplorerMalformedDocumentException($"Disk Explorer XML report exceeds the maximum supported item count of {maxItems}.");
