using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Runtime.PluginMarketplace.Activation;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Activation;

/// <summary>
/// The activation service reconciles host capabilities through the supplied adapter: one start per pass, no
/// restart while the same instance stays discovered, and exactly one stop when the capability disappears.
/// </summary>
public sealed class PluginActivationServiceTests
{
    [Fact]
    public async Task RepeatedDiscoveryPasses_ActivateOnceAndKeepTheCapabilityRunning()
    {
        var capability = new CountingCapability();
        var plugins = Plugins(capability);

        var service = new PluginActivationService(new FakeActivationAdapter());
        await service.ApplyAsync(plugins);
        await service.ApplyAsync(plugins);
        await service.ApplyAsync(plugins);

        Assert.Equal(1, capability.Activations);
        Assert.Equal(0, capability.Deactivations);
        Assert.Equal(1, service.ActiveCount);
    }

    [Fact]
    public async Task NonActivatableCapabilities_AreIgnoredByTheAdapter()
    {
        var capability = new CountingCapability();
        var ignored = new object();

        var service = new PluginActivationService(new FakeActivationAdapter());
        await service.ApplyAsync([new PluginCapabilitySet("example.plugin", [capability, ignored])]);

        Assert.Equal(1, capability.Activations);
        Assert.Equal(1, service.ActiveCount);
    }

    [Fact]
    public async Task ReplacedInstance_StopsTheOldCapabilityBeforeStartingTheNewOne()
    {
        var first = new CountingCapability();
        var second = new CountingCapability();
        var service = new PluginActivationService(new FakeActivationAdapter());

        await service.ApplyAsync(Plugins(first));
        await service.ApplyAsync(Plugins(second));

        Assert.Equal(1, first.Activations);
        Assert.Equal(1, first.Deactivations);
        Assert.Equal(1, second.Activations);
        Assert.Equal(0, second.Deactivations);
        Assert.Equal(1, service.ActiveCount);
    }

    [Fact]
    public async Task DisabledPlugin_IsDeactivatedExactlyOnce()
    {
        var capability = new CountingCapability();
        var service = new PluginActivationService(new FakeActivationAdapter());

        await service.ApplyAsync(Plugins(capability));
        await service.ApplyAsync([]);
        await service.ApplyAsync([]);

        Assert.Equal(1, capability.Activations);
        Assert.Equal(1, capability.Deactivations);
        Assert.Equal(0, service.ActiveCount);
    }

    [Fact]
    public async Task ReEnabledPlugin_StartsAgainAfterItsStop()
    {
        var capability = new CountingCapability();
        var service = new PluginActivationService(new FakeActivationAdapter());

        await service.ApplyAsync(Plugins(capability));
        await service.ApplyAsync([]);
        await service.ApplyAsync(Plugins(capability));

        Assert.Equal(2, capability.Activations);
        Assert.Equal(1, capability.Deactivations);
        Assert.Equal(1, service.ActiveCount);
    }

    [Fact]
    public async Task FailingActivation_DoesNotKeepTheCapabilityActive()
    {
        var capability = new CountingCapability { FailOnActivate = true };
        var service = new PluginActivationService(new FakeActivationAdapter());

        await service.ApplyAsync(Plugins(capability));

        Assert.Equal(1, capability.Activations);
        Assert.Equal(0, service.ActiveCount);

        capability.FailOnActivate = false;
        await service.ApplyAsync(Plugins(capability));
        Assert.Equal(2, capability.Activations);
        Assert.Equal(1, service.ActiveCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CanceledDeactivation_RetainsRunningCapabilitiesForRetry(bool shutdown)
    {
        using var cancellation = new CancellationTokenSource();
        var first = new CountingCapability { AfterDeactivate = cancellation.Cancel };
        var second = new CountingCapability();
        var service = new PluginActivationService(new FakeActivationAdapter());
        await service.ApplyAsync(Plugins(first, second));

        Task StopAsync(CancellationToken token) =>
            shutdown ? service.DeactivateAllAsync(token) : service.ApplyAsync([], token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StopAsync(cancellation.Token));

        Assert.False(first.IsRunning);
        Assert.True(second.IsRunning);
        Assert.Equal(1, service.ActiveCount);

        await StopAsync(CancellationToken.None);

        Assert.Equal(1, first.Deactivations);
        Assert.Equal(1, second.Deactivations);
        Assert.False(second.IsRunning);
        Assert.Equal(0, service.ActiveCount);
    }

    [Fact]
    public async Task CallbackCancellation_RetainsTheCapabilityThatDidNotStop()
    {
        using var cancellation = new CancellationTokenSource();
        var capability = new CountingCapability { BeforeDeactivate = cancellation.Cancel };
        var service = new PluginActivationService(new FakeActivationAdapter());
        await service.ApplyAsync(Plugins(capability));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.DeactivateAllAsync(cancellation.Token));

        Assert.True(capability.IsRunning);
        Assert.Equal(1, service.ActiveCount);

        await service.DeactivateAllAsync();

        Assert.False(capability.IsRunning);
        Assert.Equal(0, service.ActiveCount);
    }

    [Fact]
    public async Task FailingDeactivation_DefersReplacementUntilTheOriginalStops()
    {
        var original = new CountingCapability { FailOnDeactivate = true };
        var replacement = new CountingCapability();
        var service = new PluginActivationService(new FakeActivationAdapter());
        await service.ApplyAsync(Plugins(original));

        await service.ApplyAsync(Plugins(replacement));

        Assert.True(original.IsRunning);
        Assert.Equal(0, replacement.Activations);
        Assert.Equal(1, service.ActiveCount);

        original.FailOnDeactivate = false;
        await service.ApplyAsync(Plugins(replacement));

        Assert.False(original.IsRunning);
        Assert.True(replacement.IsRunning);
        Assert.Equal(1, service.ActiveCount);
    }

    private static IReadOnlyCollection<PluginCapabilitySet> Plugins(params CountingCapability[] capabilities) =>
        [new PluginCapabilitySet("example.plugin", capabilities)];

    private sealed class CountingCapability
    {
        public int Activations;

        public int Deactivations;

        public bool FailOnActivate { get; set; }
        public bool FailOnDeactivate { get; set; }
        public bool IsRunning { get; private set; }
        public Action? BeforeDeactivate { get; init; }
        public Action? AfterDeactivate { get; init; }

        public void Activate()
        {
            Interlocked.Increment(ref Activations);
            if (FailOnActivate)
            {
                throw new InvalidOperationException("Activation failed for the test.");
            }

            IsRunning = true;
        }

        public void Deactivate(CancellationToken cancellationToken)
        {
            BeforeDeactivate?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (FailOnDeactivate)
            {
                throw new InvalidOperationException("Deactivation failed for the test.");
            }

            Interlocked.Increment(ref Deactivations);
            IsRunning = false;
            AfterDeactivate?.Invoke();
        }
    }

    private sealed class FakeActivationAdapter : IPluginActivationAdapter
    {
        public bool CanActivate(object capability) => capability is CountingCapability;

        public Task ActivateAsync(object capability, CancellationToken cancellationToken)
        {
            ((CountingCapability)capability).Activate();
            return Task.CompletedTask;
        }

        public Task DeactivateAsync(object capability, CancellationToken cancellationToken)
        {
            ((CountingCapability)capability).Deactivate(cancellationToken);
            return Task.CompletedTask;
        }
    }
}
