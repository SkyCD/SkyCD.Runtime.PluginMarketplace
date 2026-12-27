using System;
using System.Collections.Generic;
using NuGet.Versioning;

namespace SkyCD.Runtime.PluginMarketplace.Tests;

internal sealed record TestMarketplaceConfiguration : IMarketplacePluginConfiguration
{
    public static TestMarketplaceConfiguration Default { get; } = new()
    {
        ContractInterfaces = [typeof(Fixture.IPluginContract)],
        SharedHostAssemblies = [typeof(Fixture.IPluginContract).Assembly.GetName().Name!],
        PluginIdAttributeFullName = typeof(Fixture.PluginIdAttribute).FullName!,
        MinHostVersionAttributeFullName = typeof(Fixture.MinHostVersionAttribute).FullName!,
        MaxHostVersionAttributeFullName = typeof(Fixture.MaxHostVersionAttribute).FullName!,
        DefaultMinHostVersion = new NuGetVersion(3, 0, 0)
    };

    public NuGetVersion HostVersion { get; init; } = new(3, 5, 0);
    public string InstallRoot { get; init; } = string.Empty;
    public string StagingRoot { get; init; } = string.Empty;
    public IReadOnlyList<Type> ContractInterfaces { get; init; } = [];
    public IReadOnlyCollection<string> SharedHostAssemblies { get; init; } = [];
    public string PluginIdAttributeFullName { get; init; } = string.Empty;
    public string MinHostVersionAttributeFullName { get; init; } = string.Empty;
    public string MaxHostVersionAttributeFullName { get; init; } = string.Empty;
    public NuGetVersion DefaultMinHostVersion { get; init; } = new(0, 0, 0);
}
