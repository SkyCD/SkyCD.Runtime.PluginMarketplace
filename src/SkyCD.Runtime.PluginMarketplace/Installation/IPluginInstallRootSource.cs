using System.Collections.Generic;
using NuGet.Versioning;

namespace SkyCD.Runtime.PluginMarketplace.Installation;

/// <summary>Host settings for routing operations across user-selectable install roots.</summary>
public interface IPluginInstallRootSource
{
    /// <summary>The destination when no install folders are configured.</summary>
    string DefaultInstallRoot { get; }

    /// <summary>Returns the current ordered install roots. The first is used for new installs.</summary>
    IReadOnlyList<string> GetConfiguredRoots();

    /// <summary>Returns the staging directory associated with a configured install root and host version.</summary>
    string GetStagingRoot(string installRoot, NuGetVersion hostVersion);
}
