using Fixture;

[assembly: PluginId("skycd.plugin.foreign-slice")]
[assembly: MinHostVersion("3.0.0")]

namespace Tests.PluginForeignSlice;

public sealed class ForeignSliceCapability : IPluginContract;
