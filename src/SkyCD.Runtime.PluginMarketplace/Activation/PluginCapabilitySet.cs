using System.Collections.Generic;

namespace SkyCD.Runtime.PluginMarketplace.Activation;

/// <summary>One discovered plugin and the capability instances it exposes to activation.</summary>
public sealed record PluginCapabilitySet(string PluginId, IReadOnlyCollection<object> Capabilities);
