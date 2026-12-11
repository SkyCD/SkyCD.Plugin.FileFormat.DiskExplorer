namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerMissingReportRootException()
    : DiskExplorerMalformedDocumentException("XML document has no report root element.");
