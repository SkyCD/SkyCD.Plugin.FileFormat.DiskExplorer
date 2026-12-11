using System;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public abstract class DiskExplorerMalformedDocumentException(string reason, Exception? inner = null)
    : InvalidOperationException($"Disk Explorer XML report is malformed: {reason}", inner)
{
}
