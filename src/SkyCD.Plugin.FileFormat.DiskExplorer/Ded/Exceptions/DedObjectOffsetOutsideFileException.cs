namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedObjectOffsetOutsideFileException()
    : DedCorruptException("object offset points outside the file.");
