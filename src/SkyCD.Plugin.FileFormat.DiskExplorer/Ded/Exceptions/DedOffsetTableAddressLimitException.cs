namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOffsetTableAddressLimitException()
    : DedModelException("offset table exceeds the 32-bit file address space.");
