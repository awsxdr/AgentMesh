using AgentMesh.Core.Models;

namespace AgentMesh.Core.Providers;

public interface IAiProvider
{
}

public interface IAiProvider<TProvider> : IAiProvider where TProvider : IAiProvider
{
    TModel CreateModel<TModel>() where TModel : class, IModel<TProvider>;
    TModel CreateModel<TModel, TOptions>(TOptions options) where TModel : class, IModelWithOptions<TProvider, TOptions>;
}
