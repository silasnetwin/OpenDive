using OpenDive.Core.Perception;

namespace OpenDive.Core.Agent;

public enum AgentMessageRole
{
    System,
    User,
    Assistant,
    Tool,
}

public sealed record AgentMessage(AgentMessageRole Role, string Content);

public sealed record ProviderRequest(
    string ModelId,
    IReadOnlyList<AgentMessage> Messages,
    IReadOnlyList<EncodedImage> Images,
    string? JsonSchema,
    double Temperature,
    int MaxOutputTokens);

public sealed record ProviderCompletion(
    string Text,
    string? ModelId,
    int? InputTokens = null,
    int? OutputTokens = null);

public interface IVisionLanguageProvider
{
    AgentProviderKind Kind { get; }

    string ProviderId { get; }

    Task<ProviderCompletion> CompleteAsync(
        ProviderRequest request,
        CancellationToken cancellationToken = default);
}

public sealed record ModelDescriptor(
    string Id,
    string DisplayName,
    string Provider,
    long? SizeBytes = null);

public interface IModelDiscovery
{
    Task<IReadOnlyList<ModelDescriptor>> ListModelsAsync(CancellationToken cancellationToken = default);
}

public interface ISecretStore
{
    Task<string?> GetAsync(string name, CancellationToken cancellationToken = default);

    Task SetAsync(string name, string value, CancellationToken cancellationToken = default);

    Task DeleteAsync(string name, CancellationToken cancellationToken = default);
}
