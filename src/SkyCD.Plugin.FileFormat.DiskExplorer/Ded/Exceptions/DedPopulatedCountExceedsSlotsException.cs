namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedPopulatedCountExceedsSlotsException()
    : DedCorruptException("populated record count exceeds the offset-table slot count.");
