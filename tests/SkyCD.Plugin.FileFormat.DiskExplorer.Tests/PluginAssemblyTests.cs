using System;
using System.Collections.Generic;
using System.Linq;
using SkyCD.Plugin.FileFormat.DiskExplorer.Ded;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited;
using SkyCD.Plugin.FileFormat.DiskExplorer.Html;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Tests;

public sealed class PluginAssemblyTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("lt")]
    public void ExposesReadWriteCapabilitiesAndLocalizesTypedErrors(string culture)
    {
        Assert.Single(typeof(DiskExplorerPlugin).GetConstructors());
        var registry = new RecordingTranslationService();
        IFileReaderCapability[] readers = [new DiskExplorerPlugin(registry), new DedPlugin(), new DiskExplorerHtmlPlugin(), new DiskExplorerDelimitedPlugin()];
        Assert.All(readers, reader => Assert.IsAssignableFrom<IFileWriterCapability>(reader));

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        foreach (var line in yaml.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var indented = line.TrimStart();
            var depth = (line.Length - indented.Length) / 2;
            if (path.Count > depth)
                path.RemoveRange(depth, path.Count - depth);

            var separator = indented.IndexOf(':');
            path.Add(indented[..separator]);
            if (indented.Length > separator + 1)
                keys.Add(string.Join('.', path));
        }

        var exceptions = typeof(DiskExplorerPlugin).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.Namespace?.EndsWith(".Exceptions", StringComparison.Ordinal) == true)
            .Where(type => typeof(Exception).IsAssignableFrom(type)).ToArray();
        Assert.NotEmpty(exceptions);
        Assert.All(exceptions, type => Assert.Contains(ExceptionTranslationKey.FromType(type), keys));
    }
}
