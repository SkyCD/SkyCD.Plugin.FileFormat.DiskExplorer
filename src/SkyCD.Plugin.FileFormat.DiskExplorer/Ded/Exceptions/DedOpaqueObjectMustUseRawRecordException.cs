namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOpaqueObjectMustUseRawRecordException()
    : DedModelException("unknown object kinds are written from their preserved raw record.");
