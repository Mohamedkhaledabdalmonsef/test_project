using System.Text;
using System.Text.Json;
using HireMe.Contracts.ContentModeration;

namespace HireMe.Services.LlmProviders;

public class GeminiModerationService : IGeminiModerationService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly ILogger<GeminiModerationService> _logger;

    public GeminiModerationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<GeminiModerationService> logger)
    {
        _httpClient = httpClientFactory.CreateClient("GeminiApi");
        _apiKey = configuration["GeminiApi:ApiKey"] ?? throw new InvalidOperationException("Gemini API Key is not configured");
        _logger = logger;
    }

    public async Task<ContentModerationResponse> ModerateContentAsync(string prompt, CancellationToken cancellationToken = default)
    {
        try
        {
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                },
                safetySettings = new[]
                {
                    new { category = "HARM_CATEGORY_HARASSMENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                    new { category = "HARM_CATEGORY_HATE_SPEECH", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                    new { category = "HARM_CATEGORY_SEXUALLY_EXPLICIT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                    new { category = "HARM_CATEGORY_DANGEROUS_CONTENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" }
                }
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var url = $"https://generativelanguage.googleapis.com/v1/models/gemini-2.5-flash:generateContent?key={_apiKey}";
            var response = await _httpClient.PostAsync(url, httpContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("test Gemini API request failed: {StatusCode} - {ErrorContent}", response.StatusCode, errorContent);
                
                return new ContentModerationResponse(
                    IsApproved: false,
                    Reason: $"API request failed with status code: {response.StatusCode}",
                    Categories: null,
                    ConfidenceScore: null,
                    DetailedAnalysis: $"فشل الطلب: {response.StatusCode}"
                );
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var geminiResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

            // Check if content was blocked by safety filters
            if (geminiResponse.TryGetProperty("promptFeedback", out var promptFeedback) &&
                promptFeedback.TryGetProperty("blockReason", out var blockReason))
            {
                var categories = new List<string>();
                
                if (promptFeedback.TryGetProperty("safetyRatings", out var safetyRatings))
                {
                    foreach (var rating in safetyRatings.EnumerateArray())
                    {
                        if (rating.TryGetProperty("category", out var category) &&
                            rating.TryGetProperty("probability", out var probability))
                        {
                            var prob = probability.GetString();
                            if (prob != "NEGLIGIBLE" && prob != "LOW")
                            {
                                categories.Add(category.GetString() ?? "UNKNOWN");
                            }
                        }
                    }
                }

                return new ContentModerationResponse(
                    IsApproved: false,
                    Reason: $"Content blocked by safety filters: {blockReason.GetString()}",
                    Categories: categories,
                    ConfidenceScore: null,
                    DetailedAnalysis: $"المحتوى محظور بواسطة مرشحات الأمان: {blockReason.GetString()}"
                );
            }

            // Parse the AI's response
            if (geminiResponse.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var candidate = candidates[0];
                if (candidate.TryGetProperty("content", out var contentObj) &&
                    contentObj.TryGetProperty("parts", out var parts) && parts.GetArrayLength() > 0)
                {
                    var part = parts[0];
                    if (part.TryGetProperty("text", out var textElement))
                    {
                        var aiResponseText = textElement.GetString();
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
                                    "Moderation result - IsApproved: {IsApproved}, Reason: {Reason}, Categories: {Categories}",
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
                                _logger.LogWarning(jsonEx, "Failed to parse AI moderation response as JSON. Raw response: {Response}", aiResponseText);
                                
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
            }

            // If we get here, could not parse response properly
            _logger.LogWarning("Unable to parse Gemini response properly. Full response: {Response}", responseContent);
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
            _logger.LogError(ex, "Error occurred while moderating content with Gemini");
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
