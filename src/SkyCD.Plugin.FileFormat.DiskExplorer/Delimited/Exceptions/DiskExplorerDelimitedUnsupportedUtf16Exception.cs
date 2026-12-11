namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedUnsupportedUtf16Exception()
    : DiskExplorerDelimitedMalformedException("UTF-16 input is not supported; save the export as UTF-8 (BOM optional) or Windows-1252.");
