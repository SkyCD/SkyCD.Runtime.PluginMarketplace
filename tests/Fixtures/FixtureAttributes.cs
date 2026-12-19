using System;

namespace Fixture;

[AttributeUsage(AttributeTargets.Assembly)]
public sealed class PluginIdAttribute(string value) : Attribute
{
    public string Value { get; } = value;
}

[AttributeUsage(AttributeTargets.Assembly)]
public sealed class MinHostVersionAttribute(string value) : Attribute
{
    public string Value { get; } = value;
}

[AttributeUsage(AttributeTargets.Assembly)]
public sealed class MaxHostVersionAttribute(string value) : Attribute
{
    public string Value { get; } = value;
}

public interface IPluginContract;
