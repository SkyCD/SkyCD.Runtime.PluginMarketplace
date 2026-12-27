using NuGet.Versioning;
using System;

namespace SkyCD.Runtime.PluginMarketplace.Tests;

/// <summary>Fixture SDK profile: the library configuration that maps to the fixture assemblies' attributes.</summary>
internal static class TestRuntimeOptions
{
    public const string ContractInterfaceFullName = "Fixture.IPluginContract";
    public const string PluginIdAttributeFullName = "Fixture.PluginIdAttribute";
    public const string MinHostVersionAttributeFullName = "Fixture.MinHostVersionAttribute";
    public const string MaxHostVersionAttributeFullName = "Fixture.MaxHostVersionAttribute";

    public static PluginRuntimeOptions Options { get; } = new()
    {
        ContractInterfaceFullNames = [ContractInterfaceFullName],
        PluginIdAttributeFullName = PluginIdAttributeFullName,
        MinHostVersionAttributeFullName = MinHostVersionAttributeFullName,
        MaxHostVersionAttributeFullName = MaxHostVersionAttributeFullName,
        DefaultMinHostVersion = new NuGetVersion(3, 0, 0)
    };
}
