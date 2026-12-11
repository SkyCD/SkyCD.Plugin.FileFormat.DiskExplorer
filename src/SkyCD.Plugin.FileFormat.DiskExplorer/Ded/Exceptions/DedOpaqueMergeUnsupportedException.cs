namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOpaqueMergeUnsupportedException()
    : DedTransferException("opaque object records cannot be merged into an existing database.");
