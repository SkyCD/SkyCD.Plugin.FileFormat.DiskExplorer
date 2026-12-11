namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedUnsupportedWritePayloadException()
    : DedModelException("write payload must be a DED database, report document, export request, or catalog rows.");
