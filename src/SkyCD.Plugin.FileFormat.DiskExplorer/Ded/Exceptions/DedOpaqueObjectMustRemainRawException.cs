namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOpaqueObjectMustRemainRawException()
    : DedCorruptException("unknown object kinds must be preserved as raw records.");
