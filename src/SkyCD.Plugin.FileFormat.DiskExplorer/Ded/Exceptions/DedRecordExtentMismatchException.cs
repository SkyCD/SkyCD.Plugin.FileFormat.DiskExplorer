namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedRecordExtentMismatchException()
    : DedCorruptException("record length does not match the stored record extent.");
