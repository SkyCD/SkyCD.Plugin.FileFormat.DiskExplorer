namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedTruncatedOpaqueIdentityException()
    : DedCorruptException("unknown object record is too short to carry identity.");
