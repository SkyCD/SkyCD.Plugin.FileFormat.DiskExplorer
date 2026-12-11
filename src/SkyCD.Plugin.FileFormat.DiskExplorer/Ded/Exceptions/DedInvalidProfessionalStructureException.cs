namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

internal sealed class DedInvalidProfessionalStructureException(string field)
    : DedCorruptException($"invalid Disk Explorer Professional {field}.");
