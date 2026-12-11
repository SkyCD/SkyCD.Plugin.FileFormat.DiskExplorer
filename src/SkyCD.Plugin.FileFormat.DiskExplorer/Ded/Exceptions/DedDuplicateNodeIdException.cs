namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedDuplicateNodeIdException()
    : DedModelException("catalog rows contain duplicate node ids.");
