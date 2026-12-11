namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedInvalidRowObjectIdException()
    : DedModelException("catalog rows contain duplicate or zero object ids.");
