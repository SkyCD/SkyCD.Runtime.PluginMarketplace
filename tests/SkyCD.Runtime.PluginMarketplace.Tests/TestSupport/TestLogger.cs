using System;
using Microsoft.Extensions.Logging;

namespace SkyCD.Runtime.PluginMarketplace.Tests;

/// <summary>Logger that discards every entry; the library only requires an <see cref="ILogger{TCategoryName}"/>.</summary>
internal sealed class TestLogger<TCategoryName> : ILogger<TCategoryName>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => false;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
    }
}
