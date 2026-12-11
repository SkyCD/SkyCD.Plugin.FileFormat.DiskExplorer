namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingObjectChildException()
    : DedModelException("object references a missing child.");
