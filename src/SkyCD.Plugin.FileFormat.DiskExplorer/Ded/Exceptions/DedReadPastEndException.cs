namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedReadPastEndException()
    : DedCorruptException("read range extends beyond the end of the file.");
