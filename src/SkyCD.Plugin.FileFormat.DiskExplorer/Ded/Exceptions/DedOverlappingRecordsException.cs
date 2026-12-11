namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOverlappingRecordsException()
    : DedCorruptException("object records partially overlap.");
