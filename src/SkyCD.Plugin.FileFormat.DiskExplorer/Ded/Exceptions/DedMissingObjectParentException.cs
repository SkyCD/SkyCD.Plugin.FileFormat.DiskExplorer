namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingObjectParentException()
    : DedModelException("object references a missing parent.");
