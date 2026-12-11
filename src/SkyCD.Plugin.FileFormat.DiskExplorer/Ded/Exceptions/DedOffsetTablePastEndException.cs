namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOffsetTablePastEndException()
    : DedCorruptException("offset table extends beyond the end of the file.");
