namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedInvalidJsonRowException()
    : DedModelException("JSON array items must be objects.");
