namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingExportSourceException()
    : DedModelException("export request has neither a source database nor catalog rows.");
