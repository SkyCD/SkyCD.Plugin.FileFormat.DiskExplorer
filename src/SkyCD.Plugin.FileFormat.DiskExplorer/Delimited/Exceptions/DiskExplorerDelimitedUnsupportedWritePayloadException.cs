namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Exceptions;

public sealed class DiskExplorerDelimitedUnsupportedWritePayloadException()
    : DiskExplorerDelimitedMalformedException("Export payload must be catalog rows or delimited export options.");
