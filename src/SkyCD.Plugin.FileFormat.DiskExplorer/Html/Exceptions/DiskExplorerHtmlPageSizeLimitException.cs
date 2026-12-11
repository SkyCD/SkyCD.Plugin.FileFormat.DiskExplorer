namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlPageSizeLimitException(object? what, object? maxBytes)
    : DiskExplorerHtmlMalformedDocumentException($"Report {what} exceeds the maximum supported size of {maxBytes} bytes.");
