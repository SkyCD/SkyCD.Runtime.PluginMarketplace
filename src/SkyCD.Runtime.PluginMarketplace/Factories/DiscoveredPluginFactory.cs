using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SkyCD.Runtime.PluginMarketplace.Discovery;
using SkyCD.Runtime.PluginMarketplace.Installation;

namespace SkyCD.Runtime.PluginMarketplace.Factories;

/// <summary>Reads discovery metadata and identifies contribution types without activating them.</summary>
public sealed class DiscoveredPluginFactory(PluginRuntimeOptions options)
{
    public DiscoveredPlugin? ReadMetadata(Assembly assembly)
    {
        var name = assembly.GetName();
        if (string.IsNullOrWhiteSpace(name.Name))
        {
            return null;
        }

        var file = ReadFileIdentity(assembly.Location);
        return new DiscoveredPlugin
        {
            Id = file?.PluginId ?? ReadStrings(assembly, options.PluginIdAttributeFullName).FirstOrDefault()
                ?? name.Name,
            Name = assembly.GetCustomAttribute<AssemblyTitleAttribute>()?.Title ?? name.Name,
            Version = name.Version ?? new Version(1, 0, 0, 0),
            MinHostVersion = PluginCompatibilityEvaluator.TryParseBound(file?.MinHostVersion)
                ?? PluginCompatibilityEvaluator.TryParseBound(ReadStrings(assembly, options.MinHostVersionAttributeFullName).FirstOrDefault())
                ?? options.DefaultMinHostVersion,
            MaxHostVersion = PluginCompatibilityEvaluator.TryParseBound(file?.MaxHostVersion)
                ?? PluginCompatibilityEvaluator.TryParseBound(ReadStrings(assembly, options.MaxHostVersionAttributeFullName).FirstOrDefault()),
            Description = assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? string.Empty,
            ProjectUrl = ReadUrl(assembly, "PackageProjectUrl", "ProjectUrl", "RepositoryUrl"),
            FileName = Path.GetFileName(assembly.Location),
            AssemblyLocation = assembly.Location,
            RequiredPluginIds = ReadStrings(assembly, options.RequiredPluginAttributeFullName)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
        };
    }

    /// <summary>Returns concrete contribution types in deterministic order for host activation.</summary>
    public IReadOnlyList<Type> FindContributionTypes(Assembly assembly, Func<Type, bool>? additionalContribution = null) =>
        assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.ContainsGenericParameters)
            .Where(type => type.GetInterfaces().Any(face =>
                face.FullName is { } name && options.ContractInterfaceFullNames.Contains(name, StringComparer.Ordinal)) ||
                additionalContribution?.Invoke(type) == true)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

    internal static IEnumerable<string> ReadStrings(Assembly assembly, string attributeName) =>
        assembly.GetCustomAttributesData()
            .Where(attribute => string.Equals(attribute.AttributeType.FullName, attributeName, StringComparison.Ordinal))
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value)
            .OfType<string>()
            .Where(value => !string.IsNullOrWhiteSpace(value));

    private PluginAssemblyAttributes? ReadFileIdentity(string location)
    {
        if (!File.Exists(location))
        {
            return null;
        }

        try
        {
            return PluginAssemblyAttributes.TryRead(location, options);
        }
        catch (Exception exception) when (exception is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? ReadUrl(Assembly assembly, params string[] keys)
    {
        var attributes = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        var value = keys.Select(key => attributes.FirstOrDefault(attribute =>
            string.Equals(attribute.Key, key, StringComparison.OrdinalIgnoreCase))?.Value)
            .FirstOrDefault(candidate => candidate is not null);
        return Uri.TryCreate(value, UriKind.Absolute, out _) ? value : null;
    }
}
