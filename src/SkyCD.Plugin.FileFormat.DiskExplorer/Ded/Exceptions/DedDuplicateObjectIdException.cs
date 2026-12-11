namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedDuplicateObjectIdException()
    : DedModelException("object ids are not unique.");
