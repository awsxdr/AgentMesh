using AgentMesh.Core.Providers;

namespace AgentMesh.Core.Models;

public interface ITextResponseModel : IModel
{
    Task<string> RespondToText(string text, string? suffix = null);
}

public interface ITextResponseModel<TProvider> : ITextResponseModel, IModel<TProvider> where TProvider : IAiProvider<TProvider>;
public interface ITextResponseModel<TProvider, TOptions> : ITextResponseModel, IModelWithOptions<TProvider, TOptions> where TProvider : IAiProvider<TProvider>;
