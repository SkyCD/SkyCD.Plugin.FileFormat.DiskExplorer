namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOnDiskGraphCycleException()
    : DedCorruptException("object graph contains a cycle.");
