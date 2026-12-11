namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedObjectGraphCycleException()
    : DedModelException("object graph contains a cycle.");
