namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingOnDiskChildException()
    : DedCorruptException("object references a missing child.");
