using NuGet.Versioning;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace SkyCD.Runtime.PluginMarketplace;

/// <summary>
/// Host SDK profile consumed by the library. The library never references the host's plugin SDK types; the
/// host describes them here by metadata name so discovery, install validation and loading work for any SDK.
/// </summary>
public sealed record PluginRuntimeOptions
{
    /// <summary>
    /// Full names of the contract interfaces that mark a type as a plugin capability. Empty disables the
    /// capability check, so any concrete public type with a parameterless constructor marks an entry assembly.
    /// </summary>
    public IReadOnlyCollection<string> ContractInterfaceFullNames { get; init; } = [];

    /// <summary>Full name of the assembly attribute carrying the plugin id, or empty when the assembly name is used.</summary>
    public string PluginIdAttributeFullName { get; init; } = string.Empty;

    /// <summary>Full name of the assembly attribute carrying the minimum host version, or empty when none is read.</summary>
    public string MinHostVersionAttributeFullName { get; init; } = string.Empty;

    /// <summary>Full name of the assembly attribute carrying the maximum host version, or empty when none is read.</summary>
    public string MaxHostVersionAttributeFullName { get; init; } = string.Empty;

    /// <summary>
    /// Simple assembly names always loaded from the host's default context, shared with every plugin instead of
    /// being resolved from the plugin folder.
    /// </summary>
    public IReadOnlyCollection<string> SharedHostAssemblies { get; init; } = [];

    /// <summary>Assembly containing host-owned capabilities. Discovery skips its on-disk copies.</summary>
    public Assembly? BuiltInPluginAssembly { get; init; }

    /// <summary>Full name of the repeatable attribute whose first argument is a required plugin id.</summary>
    public string RequiredPluginAttributeFullName { get; init; } = string.Empty;

    /// <summary>Host version assumed when a plugin declares no minimum host version.</summary>
    public NuGetVersion DefaultMinHostVersion { get; init; } = new(0, 0, 0);

    /// <summary>
    /// Optional override for deciding whether a metadata-only type makes its assembly a plugin entry. When
    /// set it replaces the default concrete-type, contract-interface and parameterless-constructor check.
    /// </summary>
    public Func<Type, bool>? EntryTypePredicate { get; init; }
}
