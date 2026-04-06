using AgentMesh.Core.Providers;

namespace AgentMesh.Core.Models;

public interface IModel;

public interface IModel<TProvider> : IModel where TProvider : IAiProvider
{ 
    TProvider Provider { get; protected init; }
}

public interface IModelWithOptions<TProvider, TOptions> : IModel where TProvider : IAiProvider
{
    TProvider Provider { get; protected init; }
    TOptions Options { get; protected init; }
}