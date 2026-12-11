namespace SkyCD.Plugin.FileFormat.DiskExplorer.Ded.Exceptions;

public sealed class DedUnknownTextEncodingException(object? field)
    : DedCorruptException($"text field '{field}' declares an unknown encoding.");
