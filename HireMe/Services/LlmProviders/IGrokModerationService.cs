using HireMe.Contracts.ContentModeration;

namespace HireMe.Services.LlmProviders;

public interface IGrokModerationService
{
    Task<ContentModerationResponse> ModerateContentAsync(string prompt, CancellationToken cancellationToken = default);
}
