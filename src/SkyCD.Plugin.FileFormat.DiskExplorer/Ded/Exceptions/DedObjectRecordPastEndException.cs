namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedObjectRecordPastEndException()
    : DedCorruptException("object record extends beyond the end of the file.");
