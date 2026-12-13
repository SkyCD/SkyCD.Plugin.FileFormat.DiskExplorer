namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

internal sealed class DedUnsupportedProfessionalExportException(string field)
    : DedModelException($"cannot write Disk Explorer Professional {field}.");
