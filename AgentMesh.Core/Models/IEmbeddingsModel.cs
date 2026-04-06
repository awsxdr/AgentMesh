using AgentMesh.Core.Providers;

namespace AgentMesh.Core.Models;

public interface IEmbeddingsModel
{
    Task<float[][]> GenerateEmbeddings(string text);
}

public interface IEmbeddingsModel<TProvider> : IEmbeddingsModel, IModel<TProvider> where TProvider : IAiProvider;
public interface IEmbeddingsModel<TProvider, TOptions> : IEmbeddingsModel, IModelWithOptions<TProvider, TOptions> where TProvider : IAiProvider;