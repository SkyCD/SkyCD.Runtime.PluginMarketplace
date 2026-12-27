using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using SkyCD.Runtime.PluginMarketplace.Loading;
using SkyCD.Runtime.PluginMarketplace.Tests;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Loading;

public sealed class PluginEntryScannerTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void ConfiguredContractInterface_FindsDeclaringEntryAssembly()
    {
        var root = workspace.CreateDirectory("plugins");
        var installDir = workspace.CreateDirectory(Path.Combine("plugins", "example", "lib", "net10.0"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(installDir, "Slice.dll"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "ForeignSlice.dll"),
            Path.Combine(installDir, "ForeignSlice.dll"));

        var entries = PluginEntryScanner.FindEntryAssemblyPaths(root, CreateResolver(root),
            TestMarketplaceConfiguration.Default);

        Assert.Equal(["ForeignSlice.dll", "Slice.dll"],
            entries.Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WrongContractInterface_FindsNoEntryAssemblies()
    {
        var root = workspace.CreateDirectory("plugins");
        var installDir = workspace.CreateDirectory(Path.Combine("plugins", "example"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(installDir, "Slice.dll"));

        var entries = PluginEntryScanner.FindEntryAssemblyPaths(root, CreateResolver(root),
            TestMarketplaceConfiguration.Default with { ContractInterfaces = [typeof(IDisposable)] });

        Assert.Empty(entries);
    }

    [Fact]
    public void SameInterfaceNameFromDifferentAssembly_IsNotAContractMatch()
    {
        var root = workspace.CreateDirectory("plugins");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(root, "Slice.dll"));
        var lookalike = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Lookalike.Sdk"),
                AssemblyBuilderAccess.Run)
            .DefineDynamicModule("Sdk")
            .DefineType(typeof(Fixture.IPluginContract).FullName!, TypeAttributes.Interface |
                TypeAttributes.Abstract | TypeAttributes.Public)
            .CreateType()!;

        var entries = PluginEntryScanner.FindEntryAssemblyPaths(root, CreateResolver(root),
            TestMarketplaceConfiguration.Default with { ContractInterfaces = [lookalike] });

        Assert.Empty(entries);
    }

    [Fact]
    public void SharedHostAssemblyFileName_IsSkipped()
    {
        var root = workspace.CreateDirectory("plugins");
        var installDir = workspace.CreateDirectory(Path.Combine("plugins", "example"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(installDir, "SharedSdk.dll"));

        var options = TestMarketplaceConfiguration.Default with { SharedHostAssemblies = ["SharedSdk"] };

        Assert.Empty(PluginEntryScanner.FindEntryAssemblyPaths(root, CreateResolver(root), options));
    }

    [Theory]
    [InlineData(".backup-")]
    [InlineData(".REPLACE-")]
    [InlineData(".uninstall-")]
    public void MarketplaceWorkingFolders_AreNotScanned(string prefix)
    {
        var root = workspace.CreateDirectory("plugins");
        var working = workspace.CreateDirectory(Path.Combine("plugins", prefix + "test-123", "lib", "net10.0"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), Path.Combine(working, "Slice.dll"));

        Assert.Empty(PluginEntryScanner.FindEntryAssemblyPaths(root, CreateResolver(root),
            TestMarketplaceConfiguration.Default));
    }

    [Fact]
    public void UnreadableAssembly_IsReportedWithoutThrowing()
    {
        var root = workspace.CreateDirectory("plugins");
        File.WriteAllText(Path.Combine(root, "broken.dll"), "not a CLR assembly");

        var unreadable = PluginEntryScanner.FindUnreadableAssemblyPaths(root, TestMarketplaceConfiguration.Default);

        Assert.Equal(Path.Combine(root, "broken.dll"), Assert.Single(unreadable));
    }

    private static PathAssemblyResolver CreateResolver(string root)
    {
        var paths = Directory.EnumerateFiles(root, "*.dll", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
            .Append(typeof(Fixture.IPluginContract).Assembly.Location)
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.Ordinal);
        return new PathAssemblyResolver(paths);
    }
}
