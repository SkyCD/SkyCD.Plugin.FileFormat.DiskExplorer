namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlPageCountLimitException(object? maxPages)
    : DiskExplorerHtmlMalformedDocumentException($"Report exceeds the maximum supported page count of {maxPages}.");
