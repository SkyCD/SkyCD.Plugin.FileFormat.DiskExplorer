namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedReservedOnDiskObjectIdException()
    : DedCorruptException("object id zero is reserved.");
