namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedSelectionIsNotVolumeException()
    : DedTransferException("a selected object is not a volume.");
