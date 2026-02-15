using HireMe.Contracts.ContentModeration;

namespace HireMe.Services.LlmProviders;

public interface IGeminiModerationService
{
    Task<ContentModerationResponse> ModerateContentAsync(string prompt, CancellationToken cancellationToken = default);
}
