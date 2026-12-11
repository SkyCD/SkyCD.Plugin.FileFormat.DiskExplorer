using System;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Exceptions;

public sealed class DiskExplorerXmlParseException(Exception innerException)
    : DiskExplorerMalformedDocumentException("The Disk Explorer XML report could not be parsed.", innerException);
