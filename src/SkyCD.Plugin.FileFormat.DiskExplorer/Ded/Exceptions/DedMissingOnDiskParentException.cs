namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingOnDiskParentException()
    : DedCorruptException("object references a missing parent.");
