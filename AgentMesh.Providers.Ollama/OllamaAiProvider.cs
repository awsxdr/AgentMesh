using AgentMesh.Core;
using AgentMesh.Core.Messages;
using AgentMesh.Core.Models;
using AgentMesh.Core.Providers;
using Func;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace AgentMesh.Providers.Ollama;

public class OllamaAiProvider : IAiProvider<OllamaAiProvider>
{
    public string ApiUrl { get; }

    private readonly HttpClient _httpClient = new();
    private readonly JsonSerializerOptions _jsonSerializerOptions;

    public OllamaAiProvider(
        string apiUrl = "http://localhost:11434/api"
        )
    {
        ApiUrl = apiUrl;
        _httpClient.Timeout = TimeSpan.FromMinutes(5);

        _httpClient.BaseAddress = new Uri(ApiUrl);
        _jsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    }

    public TModel CreateModel<TModel>() where TModel : class, IModel<OllamaAiProvider> =>
        throw new ArgumentException("Model not supported");

    public TModel CreateModel<TModel, TOptions>(TOptions options) where TModel : class, IModelWithOptions<OllamaAiProvider, TOptions>
    {
        if (typeof(TModel) == typeof(GenericOllamaModel))
            return (new GenericOllamaModel(this, (options as GenericOllamaModelOptions)!) as TModel)!;

        throw new ArgumentException("Model not supported");
    }

    public GenericOllamaModel CreateModel(GenericOllamaModelOptions options) =>
        CreateModel<GenericOllamaModel, GenericOllamaModelOptions>(options);

    public GenericOllamaModel CreateModel<TModel>(GenericOllamaModelOptions options) where TModel : GenericOllamaModel =>
        CreateModel<TModel, GenericOllamaModelOptions>(options);

    internal async Task<string> GenerateResponse(
        string modelName,
        string? prompt = null,
        string? suffix = null,
        string[]? images = null,
        string? format = null,
        string? systemPrompt = null,
        Union<bool, OllamaThinkMode>? think = null,
        bool raw = false,
        KeepAlive? keepAlive = null,
        OllamaTextGenerationOptions? options = null,
        bool returnLogProbabilities = false,
        int logProbabilityReturnCount = 0
    )
    {
        var request = new GenerateResponseRequest
        {
            Model = modelName,
            Prompt = prompt,
            Suffix = suffix,
            Images = images ?? [],
            Format = format,
            System = systemPrompt,
            Think =
                think == null ? JsonValue.Create(true)
                : think.Is<bool>(out var thinkBool) ? JsonValue.Create(thinkBool)
                : think.Is<OllamaThinkMode>(out var thinkMode) ? JsonValue.Create(thinkMode.ToString().ToLowerInvariant())
                : JsonValue.Create("true"),
            KeepAlive = keepAlive,
            Options = options,
            Stream = false,
            ReturnLogProbabilities = returnLogProbabilities,
            LogProbabilityReturnCount = logProbabilityReturnCount,
        };

        var response = await _httpClient.PostAsJsonAsync("/api/generate", request, _jsonSerializerOptions);

        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = await response.Content.ReadAsStringAsync();
            throw new Exception(errorMessage);
        }

        var responseMessage = await response.Content.ReadFromJsonAsync<OllamaGenerateResponseMessage>() ?? throw new Exception();
        return responseMessage.Response;
    }

    internal async IAsyncEnumerable<OllamaAssistantMessage> GenerateChatMessageStream(
        string modelName,
        IEnumerable<OllamaMessage> messages, 
        Tool[] tools,
        string? format = null,
        OllamaTextGenerationOptions? options = null,
        Union<bool, OllamaThinkMode>? think = null,
        KeepAlive? keepAlive = null,
        bool returnLogProbabilities = false,
        int logProbabilityReturnCount = 0
    )
    {
        var request = new GenerateChatMessageRequest {
            Model = modelName,
            Messages = messages.ToArray(),
            Tools = MapTools(tools).ToArray(),
            Format = format,
            Options = options,
            Stream = true,
            Think = 
                think == null ? JsonValue.Create(true)
                : think.Is<bool>(out var thinkBool) ? JsonValue.Create(thinkBool) 
                : think.Is<OllamaThinkMode>(out var thinkMode) ? JsonValue.Create(thinkMode.ToString().ToLowerInvariant()) 
                : JsonValue.Create("true"),
            KeepAlive = keepAlive,
            ReturnLogProbabilities = returnLogProbabilities,
            LogProbabilityReturnCount = logProbabilityReturnCount,
        };

        var response = await _httpClient.PostAsJsonAsync("/api/chat", request, _jsonSerializerOptions);

        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = await response.Content.ReadAsStringAsync();
            throw new Exception(errorMessage);
        }

        using var stream = await response.Content.ReadAsStreamAsync();
        using var streamReader = new StreamReader(stream);

        var combinedMessage = new OllamaAssistantMessage("", "", [], []);

        var toolResults = new List<OllamaMessage>();

        while (true)
        {
            var line = await streamReader.ReadLineAsync();
            var responseMessage = JsonSerializer.Deserialize<OllamaChatResponseMessage>(line ?? "{}", _jsonSerializerOptions);

            if (responseMessage == null)
                continue;

            combinedMessage += responseMessage.Message;

            if (responseMessage.Message.ToolCalls?.Any() ?? false)
            {
                toolResults.AddRange(responseMessage.Message.ToolCalls.Select(HandleToolCall(tools)));
            }

            yield return responseMessage.Message;

            if (responseMessage.Done)
                break;
        }

        if (toolResults.Any())
        {
            var afterToolResponses = GenerateChatMessageStream(modelName, [.. messages, combinedMessage, .. toolResults], tools, format, options, think, keepAlive, returnLogProbabilities, logProbabilityReturnCount);

            await foreach(var afterToolResponse in afterToolResponses)
            {
                yield return afterToolResponse; 
            }
        }
    }

    internal async Task<OllamaAssistantMessage> GenerateChatMessage(
        string modelName,
        IEnumerable<OllamaMessage> messages,
        Tool[] tools,
        string? format = null,
        OllamaTextGenerationOptions? options = null,
        Union<bool, OllamaThinkMode>? think = null,
        KeepAlive? keepAlive = null,
        bool returnLogProbabilities = false,
        int logProbabilityReturnCount = 0
    )
    {
        var responses = new List<OllamaMessage>();
        var request = new GenerateChatMessageRequest
        {
            Model = modelName,
            Messages = messages.ToArray(),
            Tools = MapTools(tools).ToArray(),
            Format = format,
            Options = options,
            Stream = false,
            Think =
                think == null ? JsonValue.Create(true)
                : think.Is<bool>(out var thinkBool) ? JsonValue.Create(thinkBool)
                : think.Is<OllamaThinkMode>(out var thinkMode) ? JsonValue.Create(thinkMode.ToString().ToLowerInvariant())
                : JsonValue.Create("true"),
            KeepAlive = keepAlive,
            ReturnLogProbabilities = returnLogProbabilities,
            LogProbabilityReturnCount = logProbabilityReturnCount,
        };

        var response = await _httpClient.PostAsJsonAsync("/api/chat", request, _jsonSerializerOptions);
        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = await response.Content.ReadAsStringAsync();
            throw new Exception(errorMessage);
        }

        var responseMessage = await response.Content.ReadFromJsonAsync<OllamaChatResponseMessage>() ?? throw new Exception();

        if(responseMessage.Message.ToolCalls?.Any() ?? false)
        {
            var toolResults = responseMessage.Message.ToolCalls.Select(HandleToolCall(tools)).ToArray();

            return await GenerateChatMessage(modelName, [.. messages, .. toolResults], tools, format, options, think, keepAlive, returnLogProbabilities, logProbabilityReturnCount);
        }

        return responseMessage.Message;
    }

    internal async Task<float[][]> GenerateEmbeddings(
        string modelName,
        string input, 
        bool truncate = true, 
        int? dimensions = null,
        KeepAlive? keepAlive = null,
        OllamaTextGenerationOptions? options = null
    )
    {
        var request = new GenerateEmbeddingsRequest
        {
            Model = modelName,
            Input = input,
            Truncate = truncate,
            Dimensions = dimensions,
            KeepAlive = keepAlive,
            Options = options,
        };

        var response = await _httpClient.PostAsJsonAsync("/api/embed", request, _jsonSerializerOptions);
        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = await response.Content.ReadAsStringAsync();
            throw new Exception(errorMessage);
        }

        var responseMessage = await response.Content.ReadFromJsonAsync<OllamaEmbeddingResponseMessage>() ?? throw new Exception();

        return responseMessage.Embeddings;
    }

    private Func<OllamaToolCall, OllamaMessage> HandleToolCall(Tool[] tools) => toolCall =>
    {
        var tool = tools.Single(t => t.Name == toolCall.Function.Name);
        var parameters = tool.Parameters.Select(p => toolCall.Function.Arguments[p.Name].Deserialize(p.Type)).ToArray();
        var result = tool.Invoke(parameters);
        return new OllamaToolResultMessage(tool.Name, JsonSerializer.SerializeToNode(result)!);
    };
    

    private IEnumerable<OllamaToolDefinition> MapTools(IEnumerable<Tool> tools)
    {
        foreach(var tool in tools)
        {
            yield return new OllamaToolDefinition(
                new OllamaToolDefinitionFunction(
                    tool.Name,
                    BuildParameterSchema(tool.Parameters),
                    tool.Description));
        }
    }

    private JsonObject BuildParameterSchema(IEnumerable<ToolParameter> parameters)
    {
        return JsonSerializer.SerializeToNode(new
        {
            type = "object",
            required = parameters.Where(p => IsRequired(p.Type)).Select(p => p.Name).ToArray(),
            properties = parameters.ToDictionary(
                p => p.Name,
                p => new
                {
                    type = TypeName(p.Type),
                    description = p.Decription,
                }),
        })!.AsObject();

        static bool IsRequired(Type type) =>
            !type.IsValueType || Nullable.GetUnderlyingType(type) != null;

        static string TypeName(Type type)
        {
            if (type.IsAssignableFrom(typeof(string)))
                return "string";
            else if (((Type[])[typeof(float), typeof(double), typeof(decimal), typeof(ulong), typeof(long), typeof(uint), typeof(int), typeof(ushort), typeof(short), typeof(byte)]).Contains(type))
                return "number";
            
            return "object";
        }
    }
}

internal record GenerateResponseRequest
{
    public required string Model { get; init; }
    public string? Prompt { get; init; }
    public string? Suffix { get; init; }
    public string[] Images { get; init; } = [];
    public string? Format { get; init; }
    public string? System { get; init; }
    public bool Stream { get; init; } = true;
    public JsonValue? Think { get; init; }
    public bool Raw { get; init; }
    [JsonPropertyName("keep_alive")]
    public KeepAlive? KeepAlive { get; init; }
    public OllamaTextGenerationOptions? Options { get; init; }
    [JsonPropertyName("logprobs")]
    public bool ReturnLogProbabilities { get; init; } = false;
    [JsonPropertyName("top_logprobs")]
    public int LogProbabilityReturnCount { get; init; } = 0;

}

internal record GenerateChatMessageRequest
{
    public required string Model { get; init; }
    public required OllamaMessage[] Messages { get; init; }
    public OllamaToolDefinition[] Tools { get; init; } = [];
    public string? Format { get; init; }
    public OllamaTextGenerationOptions? Options { get; init; }
    public bool Stream { get; init; } = true;
    public JsonValue? Think { get; init; }
    [JsonPropertyName("keep_alive")]
    public KeepAlive? KeepAlive { get; init; }
    [JsonPropertyName("logprobs")]
    public bool ReturnLogProbabilities { get; init; } = false;
    [JsonPropertyName("top_logprobs")]
    public int LogProbabilityReturnCount { get; init; } = 0;
}

internal record GenerateEmbeddingsRequest
{
    public required string Model { get; init; }
    public required string Input { get; init; }
    public bool Truncate { get; init; } = true;
    public int? Dimensions { get; init; }
    [JsonPropertyName("keep_alive")]
    public KeepAlive? KeepAlive { get; init; }
    public OllamaTextGenerationOptions? Options { get; init; }
}

[JsonDerivedType(typeof(OllamaSystemMessage))]
[JsonDerivedType(typeof(OllamaUserMessage))]
[JsonDerivedType(typeof(OllamaAssistantMessage))]
[JsonDerivedType(typeof(OllamaToolResultMessage))]
internal record OllamaMessage(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] MessageRole Role
);

internal record OllamaSystemMessage(
    string Content
) : OllamaMessage(MessageRole.System);


internal record OllamaUserMessage(
    string Content,
    string[] Images
) : OllamaMessage(MessageRole.User);


internal record OllamaAssistantMessage(
    string Content,
    string Thinking,
    string[] Images,
    [property: JsonPropertyName("tool_calls")] OllamaToolCall[] ToolCalls
) : OllamaMessage(MessageRole.Assistant)
{
    public static OllamaAssistantMessage operator +(OllamaAssistantMessage left, OllamaAssistantMessage right) =>
        new OllamaAssistantMessage(
            left.Content + right.Content,
            left.Thinking + right.Thinking,
            [.. left.Images ?? [], .. right.Images ?? []],
            [.. left.ToolCalls ?? [], .. right.ToolCalls ?? []]);
}

internal record OllamaToolResultMessage(
    [property: JsonPropertyName("tool_name")] string ToolName,
    JsonNode Content
) : OllamaMessage(MessageRole.Tool);

internal record OllamaGenerateResponseMessage(
    string Model,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt,
    string Response,
    [property: JsonPropertyName("done_reason")] string DoneReason,
    [property: JsonPropertyName("total_duration")] float TotalDuration,
    [property: JsonPropertyName("load_duration")] float LoadDuration,
    [property: JsonPropertyName("prompt_eval_count")] int PromptTokenCount,
    [property: JsonPropertyName("prompt_eval_duration")] float PromptEvalDuration,
    [property: JsonPropertyName("eval_count")] int ResponseTokenCount,
    [property: JsonPropertyName("eval_duration")] float EvalDuration,
    [property: JsonPropertyName("logprobs")] OllamaTokenProbability[] TokenProbabilities
);

internal record OllamaChatResponseMessage(
    string Model,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt,
    OllamaAssistantMessage Message,
    bool Done,
    [property: JsonPropertyName("done_reason")] string DoneReason,
    [property: JsonPropertyName("total_duration")] float TotalDuration,
    [property: JsonPropertyName("load_duration")] float LoadDuration,
    [property: JsonPropertyName("prompt_eval_count")] int PromptTokenCount,
    [property: JsonPropertyName("prompt_eval_duration")] float PromptEvalDuration,
    [property: JsonPropertyName("eval_count")] int ResponseTokenCount,
    [property: JsonPropertyName("eval_duration")] float EvalDuration,
    [property: JsonPropertyName("logprobs")] OllamaTokenProbability[] TokenProbabilities
);

internal record OllamaEmbeddingResponseMessage(
    string Model,
    float[][] Embeddings,
    [property: JsonPropertyName("total_duration")] float TotalDuration,
    [property: JsonPropertyName("load_duration")] float LoadDuration,
    [property: JsonPropertyName("prompt_eval_count")] int PromptTokenCount
);

internal record OllamaTokenProbability(
    string Token,
    [property: JsonPropertyName("logprob")] float LogProbability,
    byte[] Bytes,
    [property: JsonPropertyName("top_logprobs")] OllamaTokenProbability[] TopTokens
);

internal record OllamaToolCall(OllamaToolCallFunction Function);

internal record OllamaToolCallFunction(string Name, string Description, JsonObject Arguments);

internal record OllamaToolDefinition(OllamaToolDefinitionFunction Function)
{
    public string Type { get; } = "function";
}

internal record OllamaToolDefinitionFunction(string Name, JsonObject Parameters, string? Description);

internal record OllamaTextGenerationOptions
{
    public int? Seed { get; init; }
    public float Temperature { get; init; } = 0.1f;
    [JsonPropertyName("top_k")]
    public int? TopK { get; init; }
    [JsonPropertyName("top_p")]
    public int? TopP { get; init; }
    [JsonPropertyName("min_p")]
    public int? MinP { get; init; }
    public string? Stop { get; init; }
    [JsonPropertyName("num_ctx")]
    public int? ContextSize { get; init; }
    [JsonPropertyName("num_predict")]
    public int? MaxGeneration { get; init; }

}

internal enum MessageRole
{
    [JsonStringEnumMemberName("system")] System,
    [JsonStringEnumMemberName("user")] User,
    [JsonStringEnumMemberName("assistant")] Assistant,
    [JsonStringEnumMemberName("tool")] Tool,
}

public enum OllamaThinkMode
{
    [JsonStringEnumMemberName("high")] High,
    [JsonStringEnumMemberName("medium")] Medium,
    [JsonStringEnumMemberName("low")] Low,
}

[JsonConverter(typeof(KeepAlive.JsonConverter))]
internal class KeepAlive
{
    private readonly string _value;

    private KeepAlive(string value)
    {
        _value = value;
    }

    public static KeepAlive Minutes(int minutes) => new($"{minutes}m");
    public static KeepAlive Seconds(int seconds) => new($"{seconds}s");
    public static KeepAlive Zero => new("0");

    private sealed class JsonConverter : JsonConverter<KeepAlive>
    {
        public override KeepAlive? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var value = reader.GetString();
            return value?.Map(v => new KeepAlive(v)) ?? Zero;
        }

        public override void Write(Utf8JsonWriter writer, KeepAlive value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value._value);
        }
    }
}