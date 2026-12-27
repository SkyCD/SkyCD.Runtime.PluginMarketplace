using NuGet.Versioning;
using System;
using System.IO;
using SkyCD.Runtime.PluginMarketplace.Discovery;
using SkyCD.Runtime.PluginMarketplace.Installation;
using SkyCD.Runtime.PluginMarketplace.Tests;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Installation;

/// <summary>Covers the host-version check and the attribute reader against a host-supplied SDK profile.</summary>
public sealed class PluginCompatibilityTests
{
    private static readonly NuGetVersion DefaultMin = new(3, 0, 0);

    [Theory]
    [InlineData("3.1.0-beta.2", "3.1.0", null, false)]
    [InlineData("3.1.0", "3.1.0-beta.1", null, true)]
    [InlineData("3.1.0-beta.10", "3.1.0-beta.2", null, true)]
    [InlineData("3.1.0", "3.1.0-beta.1", "3.1.0-beta.2", false)]
    [InlineData("3.1.0+build.7", "3.1.0", "3.1.0", true)]
    public void Bounds_UsePrereleasePrecedence(string host, string min, string? max, bool expected)
    {
        Assert.Equal(expected, PluginCompatibilityEvaluator.IsCompatibleWithBounds(
            NuGetVersion.Parse(host), min, max, DefaultMin));
    }

    [Fact]
    public void Evaluator_AcceptsHostInsideStringBounds()
    {
        Assert.True(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(3, 5, 0), "3.0.0", "4.0.0",
            DefaultMin));
        Assert.False(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(2, 9, 9), "3.0.0", "4.0.0",
            DefaultMin));
        Assert.False(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(4, 0, 1), "3.0.0", "4.0.0",
            DefaultMin));
    }

    [Fact]
    public void Evaluator_TreatsUnparsableBoundsAsAbsent()
    {
        Assert.True(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(3, 5, 0), "not-a-version", null,
            DefaultMin));
        Assert.True(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(9, 9, 9), null, "not-a-version",
            DefaultMin));
        Assert.True(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(3, 0, 0), null, null, DefaultMin));
    }

    [Fact]
    public void Evaluator_FallsBackToConfiguredDefaultMinWhenMinIsAbsent()
    {
        Assert.False(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(2, 9, 9), null, null,
            DefaultMin));
        Assert.True(PluginCompatibilityEvaluator.IsCompatibleWithBounds(new NuGetVersion(2, 9, 9), null, null,
            new NuGetVersion(2, 0, 0)));
        Assert.Null(PluginCompatibilityEvaluator.TryParseBound("  "));
        Assert.Null(PluginCompatibilityEvaluator.TryParseBound("bogus"));
        Assert.Equal(new NuGetVersion(3, 0, 0), PluginCompatibilityEvaluator.TryParseBound(" 3.0.0 "));
    }

    [Fact]
    public void Snapshot_DelegatesToEvaluator()
    {
        var snapshot = new PluginAssemblyIdentitySnapshot
        {
            PluginId = "tests.snapshot",
            AssemblyName = "Tests.Snapshot",
            AssemblyVersion = "1.0.0",
            EntryAssemblyPath = "Tests.Snapshot.dll",
            MinHostVersion = "3.0.0",
            MaxHostVersion = "4.0.0"
        };

        Assert.True(snapshot.IsCompatibleWith(new NuGetVersion(3, 5, 0), DefaultMin));
        Assert.False(snapshot.IsCompatibleWith(new NuGetVersion(4, 0, 1), DefaultMin));
        Assert.Equal(new NuGetVersion(3, 0, 0), snapshot.GetEffectiveMinHostVersion(DefaultMin));
        Assert.Equal(new NuGetVersion(4, 0, 0), snapshot.EffectiveMaxHostVersion);
    }

    [Fact]
    public void Snapshot_FallsBackToDefaultMinForGarbage()
    {
        var snapshot = new PluginAssemblyIdentitySnapshot
        {
            PluginId = "tests.snapshot",
            AssemblyName = "Tests.Snapshot",
            AssemblyVersion = "1.0.0",
            EntryAssemblyPath = "Tests.Snapshot.dll",
            MinHostVersion = "bogus",
            MaxHostVersion = "bogus"
        };

        Assert.True(snapshot.IsCompatibleWith(new NuGetVersion(3, 5, 0), DefaultMin));
        Assert.Equal(new NuGetVersion(3, 0, 0), snapshot.GetEffectiveMinHostVersion(DefaultMin));
        Assert.Null(snapshot.EffectiveMaxHostVersion);
    }

    [Fact]
    public void Reader_ReadsSliceIdentityWithoutLoading()
    {
        var attributes = PluginAssemblyAttributes.TryRead(SlicePath("Slice.dll"), TestMarketplaceConfiguration.Default);

        Assert.NotNull(attributes);
        Assert.Equal("SkyCD.Plugin.SlipSlice", attributes.AssemblyName);
        Assert.Equal(new Version(2, 5, 0, 0), attributes.AssemblyVersion);
        Assert.Equal("skycd.plugin.slip-slice", attributes.PluginId);
        Assert.Equal("3.0.0", attributes.MinHostVersion);
        Assert.Equal("4.0.0", attributes.MaxHostVersion);
    }

    [Fact]
    public void Reader_ReadsMissingMaxAsAbsent()
    {
        var attributes = PluginAssemblyAttributes.TryRead(SlicePath("ForeignSlice.dll"), TestMarketplaceConfiguration.Default);

        Assert.NotNull(attributes);
        Assert.Equal("skycd.plugin.foreign-slice", attributes.PluginId);
        Assert.Equal("3.0.0", attributes.MinHostVersion);
        Assert.Null(attributes.MaxHostVersion);
    }

    [Fact]
    public void Reader_IgnoresAttributesWhenOptionsNameDifferentAttributes()
    {
        var attributes = PluginAssemblyAttributes.TryRead(SlicePath("Slice.dll"), new TestMarketplaceConfiguration());

        Assert.NotNull(attributes);
        Assert.Equal("SkyCD.Plugin.SlipSlice", attributes.AssemblyName);
        Assert.Null(attributes.PluginId);
        Assert.Null(attributes.MinHostVersion);
        Assert.Null(attributes.MaxHostVersion);
    }

    [Fact]
    public void Reader_ReturnsNullPluginIdForNonPluginAssembly()
    {
        var libraryPath = typeof(IMarketplacePluginConfiguration).Assembly.Location;
        var attributes = PluginAssemblyAttributes.TryRead(libraryPath, TestMarketplaceConfiguration.Default);

        Assert.NotNull(attributes);
        Assert.Null(attributes.PluginId);
        Assert.Null(attributes.MinHostVersion);
        Assert.Null(attributes.MaxHostVersion);
    }

    private static string SlicePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, fileName);
}
