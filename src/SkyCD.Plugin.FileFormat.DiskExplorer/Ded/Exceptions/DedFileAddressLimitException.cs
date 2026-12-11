namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedFileAddressLimitException()
    : DedModelException("serialized database exceeds the 32-bit file address space.");
