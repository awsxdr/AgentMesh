using AgentMesh.Core;
using AgentMesh.Core.Messages;
using AgentMesh.Core.Models;
using Func;

namespace AgentMesh.Providers.Ollama;

public record GenericOllamaModelOptions(string ModelName);

public class GenericOllamaModel 
    : ITextChatModel<OllamaAiProvider, GenericOllamaModelOptions>
    , ITextResponseModel<OllamaAiProvider, GenericOllamaModelOptions>
    , IEmbeddingsModel<OllamaAiProvider, GenericOllamaModelOptions>
{
    public string SystemPrompt { get; internal init; } = "";
    public float Temperature { get; internal init; } = 0.1f;
    public Union<bool, OllamaThinkMode> Think { get; internal init; } = true;
    public Tool[] Tools { get; internal init; } = [];
    public OllamaAiProvider Provider { get; init; }
    public GenericOllamaModelOptions Options { get; init; }

    internal GenericOllamaModel(OllamaAiProvider provider, GenericOllamaModelOptions options)
    {
        Provider = provider;
        Options = options;
    }

    internal GenericOllamaModel(GenericOllamaModel source)
    {
        Provider = source.Provider;
        Options = source.Options;
        (SystemPrompt, Temperature, Think, Tools) = source;
    }

    public void Deconstruct(out string systemPrompt, out float temperature, out Union<bool, OllamaThinkMode> think, out Tool[] tools) =>
        (systemPrompt, temperature, think, tools) = 
        (SystemPrompt, Temperature, Think, Tools);

    public async Task<AgentMessage> GenerateMessage(IEnumerable<Message> conversation)
    {
        OllamaMessage[] messages = [
            ..(string.IsNullOrEmpty(SystemPrompt) ? (OllamaMessage[])[] : [new OllamaSystemMessage(SystemPrompt)]),
            ..conversation.Select(ConvertMessage)
        ];

        var result = await Provider.GenerateChatMessage(
            Options.ModelName, 
            messages, 
            Tools, 
            think: Think,
            options: new()
            {
                Temperature = Temperature,
            }
        );

        return new AgentMessage() { Text = result.Content };
    }

    public async IAsyncEnumerable<AgentMessage> GenerateMessageStream(IEnumerable<Message> conversation)
    {
        OllamaMessage[] messages = [
            ..(string.IsNullOrEmpty(SystemPrompt) ? (OllamaMessage[])[] : [new OllamaSystemMessage(SystemPrompt)]),
            ..conversation.Select(ConvertMessage)
        ];

        var result = Provider.GenerateChatMessageStream(
            Options.ModelName, 
            messages, 
            Tools, 
            think: Think,
            options: new()
            {
                Temperature = Temperature,
            }
        );
        await foreach(var message in result)
        {
            yield return new AgentMessage() { Text = message.Content };
        }
    }

    public async Task<float[][]> GenerateEmbeddings(string text)
    {
        var embeddings = await Provider.GenerateEmbeddings(Options.ModelName, text);

        return embeddings;
    }

    public async Task<string> RespondToText(string text, string? suffix = null)
    {
        var result = await Provider.GenerateResponse(
            Options.ModelName,
            text,
            suffix,
            systemPrompt: SystemPrompt,
            think: Think,
            options: new()
            {
                Temperature = Temperature
            });

        return result;
    }

    private OllamaMessage ConvertMessage(Message message) =>
        message switch
        {
            UserMessage u => new OllamaUserMessage(u.Text, u.Images.Select(i => i.ToString()).ToArray()),
            AgentMessage a => new OllamaAssistantMessage(a.Text, "", [], []),
            _ => throw new ArgumentException()
        };
}

public static class GenericOllamaModelExtensions
{
    public static GenericOllamaModel WithSystemPrompt(this GenericOllamaModel model, string systemPrompt) =>
        new GenericOllamaModel(model)
        {
            SystemPrompt = systemPrompt,
        };

    public static GenericOllamaModel WithTemperature(this GenericOllamaModel model, float temperature) =>
        new GenericOllamaModel(model)
        {
            Temperature = temperature,
        };

    public static GenericOllamaModel WithThinking(this GenericOllamaModel model, Union<bool, OllamaThinkMode> thinking) =>
        new GenericOllamaModel(model)
        {
            Think = thinking,
        };

    public static GenericOllamaModel WithTools(this GenericOllamaModel model, params Delegate[] tools) =>
        new GenericOllamaModel(model)
        {
            Tools = [.. model.Tools, .. tools],
        };
}