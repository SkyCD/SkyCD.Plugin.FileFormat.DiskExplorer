namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlEmptyPageException(object? what)
    : DiskExplorerHtmlMalformedDocumentException($"Report {what} is empty.");
