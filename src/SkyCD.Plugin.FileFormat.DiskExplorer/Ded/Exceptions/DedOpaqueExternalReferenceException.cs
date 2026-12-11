namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedOpaqueExternalReferenceException()
    : DedTransferException("an opaque object references data outside the selection.");
