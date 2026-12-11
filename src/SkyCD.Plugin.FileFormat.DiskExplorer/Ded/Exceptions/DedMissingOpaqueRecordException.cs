namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingOpaqueRecordException()
    : DedModelException("unknown object kind has no preserved raw record.");
