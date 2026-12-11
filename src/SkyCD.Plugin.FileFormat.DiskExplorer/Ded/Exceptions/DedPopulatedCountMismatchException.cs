namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedPopulatedCountMismatchException()
    : DedCorruptException("populated record count does not match the non-zero table entries.");
