namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedObjectRecordLengthLimitException()
    : DedModelException("object record exceeds the 32-bit record length field.");
