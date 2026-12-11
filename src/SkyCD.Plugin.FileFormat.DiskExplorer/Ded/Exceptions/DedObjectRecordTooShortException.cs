namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedObjectRecordTooShortException()
    : DedCorruptException("object record length is smaller than the record prefix.");
