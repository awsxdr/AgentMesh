using AgentMesh.Core;
using AgentMesh.Core.Messages;
using AgentMesh.Providers.Ollama;

var provider = new OllamaAiProvider();

var model = provider.CreateModel<GenericOllamaModel>(new("embeddinggemma"))
    //.WithModel("qwen3:4b")
    //.WithModel("deepseek-r1:8b")
    //.WithModel("gemma3:1b")
    .WithThinking(false)
    .WithTemperature(.5f)
    //.WithSystemPrompt("You are a friendly assistant")
    //.WithTools(GetWeather, ConvertCelsiusToFahrenheit)
    ;

//var text = await model.CompleteText("""
//Return the next 3 most likely words following the following text. Return only the three words, do not provide any additional context or commentary.

//> \"Nasa astronauts Reid Wiseman, Victor Glover, and Christina Koch, and Canadian Space Agency astronaut Jeremy Hansen have entered the third day of their mission on the Orion spacecraft that will\";
//""");
//var text = await model.RespondToText("Hello!");

//Console.WriteLine(text);

//var messages = new List<Message>();

//messages.Add(new UserMessage 
//{ 
//    Text = "Describe this image", 
//    Images = [await Image.FromUrl(new("https://cdn.shopify.com/s/files/1/0424/4606/1723/files/Syrian-Hamster_grande.jpg?v=1594383125"))] 
//});

//messages.Add(new UserMessage { Text = "Hello!" });
//messages.Add(await model.GenerateMessage(messages));

//messages.Add(new UserMessage { Text = "Can you tell me a joke?" });
//messages.Add(await model.GenerateMessage(messages));

//messages.Add(new UserMessage { Text = "Yes, please" });
//messages.Add(await model.GenerateMessage(messages));

//messages.Add(new UserMessage { Text = "Get me the weather in New York with the temperature in fahrenheit" });
//messages.Add(new UserMessage { Text = "Tell me a short story suitable as a bedtime story for a 5 year old boy" });
//messages.Add(new UserMessage { Text = "Summarize Tolkien's themes in the Lord of the Rings" });
//await foreach(var message in model.GenerateMessageStream(messages))
//{
//    Console.Write(message.Text);
//}
//Console.WriteLine();

//messages.Add(await model.GenerateMessage(messages));

//foreach (var message in messages)
//{
//    Console.Write(message switch
//    {
//        UserMessage => "user> ",
//        AgentMessage => "agent> ",
//        _ => "other> "
//    });
//    Console.WriteLine(message.Text);
//}

var embeddings = await model.GenerateEmbeddings("Hello, World!");

//Console.WriteLine(JsonSerializer.Serialize(messages));

[ToolName("GetWeather")]
[ToolDescription("Gets the weather for a given city or town")]
string GetWeather([ParameterDescription("The location to retrieve weather for")] string location)
{
    return "Overcast, average of 12°C, rain this evening";
}

[ToolName("ConvertCelsiusToFahrenheit")]
[ToolDescription("Converts celsius to fahrenheit")]
float ConvertCelsiusToFahrenheit(float temperature) => temperature * 9f / 5f + 32f;