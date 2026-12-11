namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerMixedItemContentException()
    : DiskExplorerMalformedDocumentException($"ITEM element mixes child elements with text content.");
