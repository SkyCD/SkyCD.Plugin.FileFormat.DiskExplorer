namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedInvalidSignatureException()
    : DedCorruptException("fixed header magic is not DEDB.");
