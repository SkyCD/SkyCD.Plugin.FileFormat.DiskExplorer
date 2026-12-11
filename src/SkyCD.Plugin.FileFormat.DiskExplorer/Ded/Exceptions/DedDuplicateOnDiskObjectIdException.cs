namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedDuplicateOnDiskObjectIdException()
    : DedCorruptException("object ids are not unique.");
