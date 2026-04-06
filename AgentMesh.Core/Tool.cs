using System.Reflection;
using System.Text.Json;

namespace AgentMesh.Core;

public class Tool
{
    public string Name { get; }
    public string? Description { get; }
    public Type ReturnType { get; }
    public ToolParameter[] Parameters { get; }

    private readonly Delegate _method;

    private Tool(Delegate method)
    {
        Name = method.Method.GetCustomAttribute<ToolNameAttribute>()?.Name ?? method.Method.Name;
        Description = method.Method.GetCustomAttribute<ToolDescriptionAttribute>()?.Description;
        ReturnType = method.Method.ReturnType;

        Parameters = method.Method.GetParameters().Select(p => new ToolParameter(
            p.Name ?? throw new ArgumentException(),
            p.ParameterType,
            p.GetCustomAttribute<ParameterDescriptionAttribute>()?.Description
        )).ToArray();

        _method = method;
    }

    public static implicit operator Tool(Delegate method) => new(method);

    public string Invoke(params object?[] parameters)
    {
        if (parameters.Length != Parameters.Length)
            throw new ArgumentException();

        return JsonSerializer.Serialize(_method.DynamicInvoke(parameters));
    }
}

public record ToolParameter(string Name, Type Type, string? Decription);

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ToolNameAttribute(string name) : Attribute
{
    public string Name => name;
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ToolDescriptionAttribute(string description) : Attribute
{
    public string Description => description;
}

[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class ParameterDescriptionAttribute(string description) : Attribute
{
    public string Description => description;
}
