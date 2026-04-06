namespace AgentMesh.Core.Messages;

public abstract record Message
{
    public required string Text { get; init; }
}

public record UserMessage : Message
{
    public Image[] Images { get; init; } = [];
}

public record AgentMessage : Message
{
    public ToolCall[] ToolCalls { get; init; } = [];
}

public record ToolCall
{
}

public record ToolResponseMessage : Message
{

}