using System.Threading;
using System.Threading.Tasks;

namespace SkyCD.Runtime.PluginMarketplace.Activation;

/// <summary>
/// Host-supplied activation hooks for capability instances. The library never references the host's plugin SDK
/// types, so the host decides which discovered capabilities take part in activation and how they start and stop.
/// </summary>
public interface IPluginActivationAdapter
{
    /// <summary>True when the capability instance takes part in activation reconciliation.</summary>
    bool CanActivate(object capability);

    Task ActivateAsync(object capability, CancellationToken cancellationToken);

    Task DeactivateAsync(object capability, CancellationToken cancellationToken);
}
