namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlUnavailableWindows1252Exception()
    : DiskExplorerHtmlMalformedDocumentException("Report declares Windows-1252 but the code page is unavailable on this platform.");
