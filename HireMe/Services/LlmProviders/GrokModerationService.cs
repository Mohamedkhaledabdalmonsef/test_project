using System.Text;
using System.Text.Json;
using HireMe.Contracts.ContentModeration;

namespace HireMe.Services.LlmProviders;

public class GrokModerationService : IGrokModerationService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly ILogger<GrokModerationService> _logger;

    public GrokModerationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<GrokModerationService> logger)
    {
        _httpClient = httpClientFactory.CreateClient("GrokApi");
        _apiKey = configuration["GrokApi:ApiKey"] ?? throw new InvalidOperationException("Grok API Key is not configured");
        _logger = logger;
    }

    public async Task<ContentModerationResponse> ModerateContentAsync(string prompt, CancellationToken cancellationToken = default)
    {
        try
        {
            var requestBody = new
            {
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "You are a professional content moderator for a hiring platform. Analyze content and respond only with valid JSON."
                    },
                    new
                    {
                        role = "user",
                        content = prompt
                    }
                },
                model = "llama-3.3-70b-versatile",
                stream = false,
                temperature = 0.3
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");

            var url = "https://api.groq.com/openai/v1/chat/completions";
            var response = await _httpClient.PostAsync(url, httpContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Grok API request failed: {StatusCode} - {ErrorContent}", response.StatusCode, errorContent);
                
                return new ContentModerationResponse(
                    IsApproved: false,
                    Reason: $"API request failed with status code: {response.StatusCode}",
                    Categories: null,
                    ConfidenceScore: null,
                    DetailedAnalysis: $"فشل الطلب: {response.StatusCode}"
                );
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var grokResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

            // Parse the AI's response
            if (grokResponse.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var choice = choices[0];
                if (choice.TryGetProperty("message", out var message) &&
                    message.TryGetProperty("content", out var contentElement))
                {
                    var aiResponseText = contentElement.GetString();
                    if (!string.IsNullOrWhiteSpace(aiResponseText))
                    {
                        try
                        {
                            // Clean the response (remove markdown code blocks if present)
                            aiResponseText = aiResponseText.Trim();
                            if (aiResponseText.StartsWith("```json"))
                            {
                                aiResponseText = aiResponseText.Substring(7);
                            }
                            if (aiResponseText.StartsWith("```"))
                            {
                                aiResponseText = aiResponseText.Substring(3);
                            }
                            if (aiResponseText.EndsWith("```"))
                            {
                                aiResponseText = aiResponseText.Substring(0, aiResponseText.Length - 3);
                            }
                            aiResponseText = aiResponseText.Trim();

                            var moderationResult = JsonSerializer.Deserialize<JsonElement>(aiResponseText);
                            
                            var isApproved = moderationResult.TryGetProperty("isApproved", out var isApprovedElement) 
                                ? isApprovedElement.GetBoolean() 
                                : true;

                            var reason = moderationResult.TryGetProperty("reason", out var reasonElement)
                                ? reasonElement.GetString() ?? "No reason provided"
                                : "No reason provided";

                            var categoriesList = new List<string>();
                            if (moderationResult.TryGetProperty("categories", out var categoriesElement) && 
                                categoriesElement.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var cat in categoriesElement.EnumerateArray())
                                {
                                    var catValue = cat.GetString();
                                    if (!string.IsNullOrWhiteSpace(catValue))
                                    {
                                        categoriesList.Add(catValue);
                                    }
                                }
                            }

                            var confidence = moderationResult.TryGetProperty("confidence", out var confidenceElement)
                                ? confidenceElement.GetDouble()
                                : (double?)null;

                            var detailedAnalysis = moderationResult.TryGetProperty("detailedAnalysis", out var analysisElement)
                                ? analysisElement.GetString()
                                : reason;

                            _logger.LogInformation(
                                "Grok moderation result - IsApproved: {IsApproved}, Reason: {Reason}, Categories: {Categories}",
                                isApproved, reason, string.Join(", ", categoriesList));

                            return new ContentModerationResponse(
                                IsApproved: isApproved,
                                Reason: reason,
                                Categories: categoriesList.Count > 0 ? categoriesList : null,
                                ConfidenceScore: confidence,
                                DetailedAnalysis: detailedAnalysis
                            );
                        }
                        catch (JsonException jsonEx)
                        {
                            _logger.LogWarning(jsonEx, "Failed to parse Grok moderation response as JSON. Raw response: {Response}", aiResponseText);
                            
                            // Fallback: check if response contains keywords indicating unsafe content
                            var lowerResponse = aiResponseText.ToLower();
                            var isUnsafe = lowerResponse.Contains("not safe") || 
                                          lowerResponse.Contains("inappropriate") ||
                                          lowerResponse.Contains("violat") ||
                                          lowerResponse.Contains("harmful") ||
                                          lowerResponse.Contains("offensive");

                            return new ContentModerationResponse(
                                IsApproved: !isUnsafe,
                                Reason: isUnsafe ? $"Content flagged by AI: {aiResponseText}" : "Content appears safe",
                                Categories: null,
                                ConfidenceScore: null,
                                DetailedAnalysis: aiResponseText
                            );
                        }
                    }
                }
            }

            // If we get here, could not parse response properly
            _logger.LogWarning("Unable to parse Grok response properly. Full response: {Response}", responseContent);
            return new ContentModerationResponse(
                IsApproved: false,
                Reason: "Unable to complete moderation analysis",
                Categories: null,
                ConfidenceScore: null,
                DetailedAnalysis: "لم يتمكن النظام من إكمال التحليل"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while moderating content with Grok");
            return new ContentModerationResponse(
                IsApproved: false,
                Reason: $"Error: {ex.Message}",
                Categories: null,
                ConfidenceScore: null,
                DetailedAnalysis: $"حدث خطأ: {ex.Message}"
            );
        }
    }
}
