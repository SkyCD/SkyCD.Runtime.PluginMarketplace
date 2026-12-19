using System;

namespace SkyCD.Runtime.PluginMarketplace.Installation.Exceptions;

/// <summary>The host could not prepare the external runtimes required by the plugin.</summary>
public sealed class PluginRuntimeProvisionException(string pluginId, Exception cause)
    : PluginInstallException($"Could not prepare required runtimes for '{pluginId}': {cause.Message}",
        PluginInstallFailureReason.RuntimeUnavailable)
{
    public Exception Cause { get; } = cause;
}
