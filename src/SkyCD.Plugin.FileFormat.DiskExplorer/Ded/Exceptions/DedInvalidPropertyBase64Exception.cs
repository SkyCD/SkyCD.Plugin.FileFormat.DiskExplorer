namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedInvalidPropertyBase64Exception(object? key)
    : DedModelException($"row property '{key}' is not valid base64.");
