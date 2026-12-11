namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedMissingSelectedVolumeException()
    : DedTransferException("a selected volume does not exist in the source database.");
