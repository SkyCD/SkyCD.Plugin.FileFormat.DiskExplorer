namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedInconsistentChildParentException()
    : DedModelException("child parent ids do not match their owning object.");
