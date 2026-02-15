using HireMe.Contracts.ContentModeration;
using HireMe.Enums;
using HireMe.Services.LlmProviders;

namespace HireMe.Services;

public interface IModerationService
{
    Task<ContentModerationResponse> ModerateContentAsync(string content, LlmProvider llmProvider, CancellationToken cancellationToken = default);
}


public class ModerationService : IModerationService
{
    private readonly IGeminiModerationService _geminiModerationService;
    private readonly IGrokModerationService _grokModerationService;
    private readonly ILogger<ModerationService> _logger;

    public ModerationService(
        IGeminiModerationService geminiModerationService,
        IGrokModerationService grokModerationService,
        ILogger<ModerationService> logger)
    {
        _geminiModerationService = geminiModerationService;
        _grokModerationService = grokModerationService;
        _logger = logger;
    }

    public async Task<ContentModerationResponse> ModerateContentAsync(
        string content, 
        LlmProvider llmProvider, 
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Moderating content using {LlmProvider}. Content length: {Length}", 
            llmProvider, 
            content?.Length ?? 0);

        if (string.IsNullOrWhiteSpace(content))
        {
            _logger.LogWarning("Cannot moderate null or empty content");
            
            return new ContentModerationResponse(
                IsApproved: false,
                Reason: "Content cannot be empty",
                Categories: null,
                ConfidenceScore: null,
                DetailedAnalysis: "لا يمكن تحليل محتوى فارغ"
            );
        }

        try
        {
            // Build the prompt with the content
            var prompt = BuildModerationPrompt(content);

            return llmProvider switch
            {
                LlmProvider.Gemini => await _geminiModerationService.ModerateContentAsync(prompt, cancellationToken),
                LlmProvider.Grok => await _grokModerationService.ModerateContentAsync(prompt, cancellationToken),
                _ => throw new ArgumentException($"Unsupported LLM provider: {llmProvider}", nameof(llmProvider))
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error moderating content with {LlmProvider}", llmProvider);
            
            return new ContentModerationResponse(
                IsApproved: false,
                Reason: $"Error occurred during content moderation: {ex.Message}",
                Categories: null,
                ConfidenceScore: null,
                DetailedAnalysis: $"حدث خطأ أثناء تحليل المحتوى: {ex.Message}"
            );
        }
    }

    public static string BuildModerationPrompt(string content)
    {
        return @$"أنت مدير محتوى محترف لمنصة توظيف تدعى 'HireMe'. دورك هو تحليل المحتوى المبلغ عنه وتحديد ما إذا كان ينتهك سياسات المنصة.

مسؤولياتك تشمل تحديد:
1. **لغة غير لائقة**: لغة مسيئة أو بذيئة أو غير مهنية
2. **محتوى تمييزي**: أي شكل من أشكال التمييز على أساس العرق أو الدين أو الجنس أو العمر أو الجنسية أو الإعاقة أو التوجه الجنسي
3. **مضايقات وخطاب كراهية**: رسائل تهديدية أو مضايقة أو كراهية
4. **محتوى جنسي صريح**: محتوى جنسي غير لائق أو إيحاءات جنسية
5. **محتوى خطير**: محتوى يروج للعنف أو الأنشطة غير القانونية أو إيذاء النفس
6. **بريد عشوائي واحتيال**: عروض وظائف احتيالية أو مخططات هرمية أو روابط مشبوهة
7. **معلومات شخصية حساسة**: مشاركة مفرطة للبيانات الشخصية الحساسة
8. **وعود غير واقعية**: وعود رواتب غير واقعية أو مخططات 'الثراء السريع'

احلل المحتوى التالي وحدد ما إذا كان ينتهك السياسات. ضع في الاعتبار سياق طلبات التوظيف والوصف الوظيفي والاتصالات المهنية.

المحتوى المراد تحليله:
""" + content + @"""

استجب فقط بكائن JSON صالح بهذا التنسيق الدقيق (بدون أي نص آخر أو تنسيق markdown):
{{
  ""isApproved"": true أو false,
  ""reason"": ""شرح مختصر بالعربية"",
  ""categories"": [""قائمة الفئات المنتهكة بالعربية""],
  ""confidence"": 0.0 إلى 1.0,
  ""detailedAnalysis"": ""تحليل تفصيلي بالعربية يمكن عرضه للمستخدم مباشرة""
}}";
    }
}
