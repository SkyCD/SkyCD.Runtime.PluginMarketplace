using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using SkyCD.Runtime.PluginMarketplace.Loading;
using SkyCD.Runtime.PluginMarketplace.Tests;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Loading;

public sealed class PluginLoadContextTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        workspace.Dispose();
    }

    [Theory]
    [InlineData("MySdk", true)]
    [InlineData("mysdk", true)]
    [InlineData("Other.Assembly", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSharedHostAssembly_MatchesOnlyConfiguredNames(string? assemblyName, bool expected) =>
        Assert.Equal(expected, PluginLoadContext.IsSharedHostAssembly(assemblyName, ["MySdk"]));

    [Fact]
    public void Constructor_RejectsEmptyDirectory()
    {
        Assert.Throws<ArgumentException>(() => new PluginLoadContext(" ", []));
    }

    [Fact]
    public void SameAssemblyInSeparateFolders_LoadsInSeparateContexts()
    {
        var firstDir = workspace.CreateDirectory("first");
        var secondDir = workspace.CreateDirectory("second");
        var source = Path.Combine(AppContext.BaseDirectory, "Slice.dll");
        var firstPath = Path.Combine(firstDir, "Entry.dll");
        var secondPath = Path.Combine(secondDir, "Entry.dll");
        File.Copy(source, firstPath);
        File.Copy(source, secondPath);

        var firstContext = new PluginLoadContext(firstDir, []);
        var secondContext = new PluginLoadContext(secondDir, []);
        try
        {
            var first = firstContext.LoadEntry(firstPath);
            var second = secondContext.LoadEntry(secondPath);

            Assert.NotSame(first, second);
            Assert.Equal(first.GetName().Name, second.GetName().Name);
            Assert.Same(firstContext, AssemblyLoadContext.GetLoadContext(first));
            Assert.Same(secondContext, AssemblyLoadContext.GetLoadContext(second));
            Assert.Equal(Path.GetFullPath(firstPath), first.Location);
            Assert.Equal(Path.GetFullPath(secondPath), second.Location);
        }
        finally
        {
            firstContext.Unload();
            secondContext.Unload();
        }
    }

    [Fact]
    public void SharedHostAssembly_ResolvesFromTheDefaultContext()
    {
        var pluginDir = workspace.CreateDirectory("shared-host");
        var entryAssembly = Assembly.GetExecutingAssembly().Location;
        var entryPath = Path.Combine(pluginDir, Path.GetFileName(entryAssembly));
        File.Copy(entryAssembly, entryPath);
        File.Copy(Path.ChangeExtension(entryAssembly, ".deps.json"), Path.ChangeExtension(entryPath, ".deps.json"));

        var hostAssembly = typeof(IMarketplacePluginConfiguration).Assembly;
        File.Copy(hostAssembly.Location, Path.Combine(pluginDir, Path.GetFileName(hostAssembly.Location)));

        var context = new PluginLoadContext(pluginDir, [hostAssembly.GetName().Name!]);
        try
        {
            context.LoadEntry(entryPath);

            Assert.Same(hostAssembly, context.LoadFromAssemblyName(hostAssembly.GetName()));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void UnloadedContext_RejectsFurtherLoads()
    {
        var pluginDir = workspace.CreateDirectory("unload");
        var entryPath = Path.Combine(pluginDir, "Entry.dll");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Slice.dll"), entryPath);

        var context = new PluginLoadContext(pluginDir, []);
        try
        {
            Assert.NotNull(context.LoadEntry(entryPath));
        }
        finally
        {
            context.Unload();
        }

        Assert.Throws<InvalidOperationException>(() => context.LoadEntry(entryPath));
    }
}
