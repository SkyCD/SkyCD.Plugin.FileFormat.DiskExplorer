namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlInvalidJsonRowException()
    : DiskExplorerHtmlMalformedDocumentException("JSON array items must be objects.");
