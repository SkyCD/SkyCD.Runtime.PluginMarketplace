using NuGet.Versioning;
using System;

namespace SkyCD.Runtime.PluginMarketplace.Discovery;

/// <summary>
/// Evaluates whether a plugin is compatible with the current host version (issue #1228).
/// This is the one place that turns raw version bounds into a verdict: the manager, the
/// catalog rules and the installer all delegate here instead of parsing versions themselves.
/// </summary>
public static class PluginCompatibilityEvaluator
{
    public static bool IsCompatible(NuGetVersion minHostVersion, NuGetVersion? maxHostVersion, NuGetVersion hostVersion)
    {
        return hostVersion >= minHostVersion &&
               (maxHostVersion is null || hostVersion <= maxHostVersion);
    }

    /// <summary>
    /// Evaluates raw attribute values as stored on the assembly. Unparsable bounds behave as
    /// absent, and the check never throws: a malformed version must read as incompatible with
    /// nothing rather than crash the scan.
    /// </summary>
    public static bool IsCompatibleWithBounds(NuGetVersion? hostVersion, string? minHostVersion, string? maxHostVersion,
        NuGetVersion defaultMinHostVersion)
    {
        ArgumentNullException.ThrowIfNull(defaultMinHostVersion);
        if (hostVersion is null)
        {
            return false;
        }

        try
        {
            var min = TryParseBound(minHostVersion) ?? defaultMinHostVersion;
            var max = TryParseBound(maxHostVersion);
            return IsCompatible(min, max, hostVersion);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Parses one raw version bound; returns null when the value is absent or malformed.</summary>
    public static NuGetVersion? TryParseBound(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return NuGetVersion.TryParse(value.Trim(), out var parsed) ? parsed : null;
    }
}
