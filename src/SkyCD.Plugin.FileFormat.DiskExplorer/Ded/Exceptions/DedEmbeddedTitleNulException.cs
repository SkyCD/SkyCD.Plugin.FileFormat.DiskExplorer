namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedEmbeddedTitleNulException()
    : DedModelException("title contains an embedded NUL character.");
