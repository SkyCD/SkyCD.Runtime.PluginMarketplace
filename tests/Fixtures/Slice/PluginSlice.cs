using Fixture;

[assembly: PluginId("skycd.plugin.slip-slice")]
[assembly: MinHostVersion("3.0.0")]
[assembly: MaxHostVersion("4.0.0")]

namespace Tests.PluginSlice;

/// <summary>Capability used only as package content; fixture assemblies are never loaded by the installer.</summary>
public sealed class SliceCapability : IPluginContract;

public static class SliceMarkers
{
    public static string Value => "slice";
}
