using System;
using System.Collections.Generic;
using NuGet.Versioning;

namespace SkyCD.Runtime.PluginMarketplace.Discovery;

/// <summary>Identity and host requirements of a discovered plugin, regardless of how its files were installed.</summary>
public class DiscoveredPlugin
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required Version Version { get; init; }

    public required NuGetVersion MinHostVersion { get; init; }

    public NuGetVersion? MaxHostVersion { get; init; }

    public string Description { get; init; } = string.Empty;

    public string? ProjectUrl { get; init; }

    public required string FileName { get; init; }

    public string AssemblyLocation { get; init; } = string.Empty;

    public IReadOnlyList<string> RequiredPluginIds { get; init; } = [];
}
