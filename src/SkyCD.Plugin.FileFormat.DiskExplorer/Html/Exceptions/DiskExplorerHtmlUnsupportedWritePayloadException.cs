namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlUnsupportedWritePayloadException()
    : DiskExplorerHtmlMalformedDocumentException("Export payload must be catalog rows or a JSON array of objects.");
