namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlMissingBundleTargetException()
    : DiskExplorerHtmlMalformedDocumentException("HTML bundle export requires a file target so the sibling page directory can be written next to it.");
