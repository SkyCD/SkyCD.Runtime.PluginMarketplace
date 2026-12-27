using NuGet.Versioning;
using System;
using System.Text.Json.Serialization;

namespace SkyCD.Runtime.PluginMarketplace.Installation;

/// <summary>
/// Plugin identity read from assembly metadata only; never produced by loading or executing plugin code.
/// </summary>
public sealed record PluginAssemblyIdentitySnapshot
{
    /// <summary>Plugin id from <c>PluginIdAttribute</c>, or the assembly simple name when the attribute is absent.</summary>
    public required string PluginId { get; init; }

    public required string AssemblyName { get; init; }

    /// <summary>Assembly identity version as a normalized string.</summary>
    public required string AssemblyVersion { get; init; }

    /// <summary><c>MinHostVersionAttribute</c> value, or <c>null</c> when absent (the host default applies).</summary>
    public string? MinHostVersion { get; init; }

    /// <summary><c>MaxHostVersionAttribute</c> value, or <c>null</c> when absent.</summary>
    public string? MaxHostVersion { get; init; }

    /// <summary>Package-relative path of the entry assembly (forward slashes).</summary>
    public required string EntryAssemblyPath { get; init; }

    public bool IsCompatibleWith(NuGetVersion hostVersion, NuGetVersion defaultMinHostVersion) =>
        Discovery.PluginCompatibilityEvaluator.IsCompatibleWithBounds(hostVersion, MinHostVersion, MaxHostVersion,
            defaultMinHostVersion);

    /// <summary>Declared minimum host version, or <paramref name="defaultMinHostVersion"/> when absent.</summary>
    public NuGetVersion GetEffectiveMinHostVersion(NuGetVersion defaultMinHostVersion) =>
        Discovery.PluginCompatibilityEvaluator.TryParseBound(MinHostVersion)
        ?? (defaultMinHostVersion ?? throw new ArgumentNullException(nameof(defaultMinHostVersion)));

    [JsonIgnore]
    public NuGetVersion? EffectiveMaxHostVersion =>
        Discovery.PluginCompatibilityEvaluator.TryParseBound(MaxHostVersion);
}
