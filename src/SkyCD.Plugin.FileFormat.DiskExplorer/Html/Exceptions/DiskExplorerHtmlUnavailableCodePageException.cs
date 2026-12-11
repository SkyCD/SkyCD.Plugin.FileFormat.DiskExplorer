namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlUnavailableCodePageException(object? codePage)
    : DiskExplorerHtmlMalformedDocumentException($"Code page {codePage} is not available on this platform.");
