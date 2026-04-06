using AgentMesh.Core.Messages;
using AgentMesh.Core.Providers;

namespace AgentMesh.Core.Models;

public interface ITextChatModel : IModel
{
    Task<AgentMessage> GenerateMessage(IEnumerable<Message> conversation);
    IAsyncEnumerable<AgentMessage> GenerateMessageStream(IEnumerable<Message> conversation);
}

public interface ITextChatModel<TProvider> : ITextChatModel, IModel<TProvider> where TProvider : IAiProvider;
public interface ITextChatModel<TProvider, TOptions> : ITextChatModel, IModelWithOptions<TProvider, TOptions> where TProvider : IAiProvider;