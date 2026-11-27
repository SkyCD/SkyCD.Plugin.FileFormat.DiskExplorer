using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var metadata = PluginAssemblyMetadata.Inspect(System.Reflection.Assembly.Load("SkyCD.Plugin.FileFormat.DiskExplorer"));

        Assert.NotEmpty(metadata.CapabilityTypes);
    }
}
