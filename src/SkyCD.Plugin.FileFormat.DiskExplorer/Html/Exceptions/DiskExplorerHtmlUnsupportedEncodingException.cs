namespace SkyCD.Plugin.FileFormat.DiskExplorer.Html.Exceptions;

public sealed class DiskExplorerHtmlUnsupportedEncodingException(object? name)
    : DiskExplorerHtmlMalformedDocumentException($"Unsupported HTML encoding '{name}'.");
