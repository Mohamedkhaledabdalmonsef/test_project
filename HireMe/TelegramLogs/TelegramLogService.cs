using Flurl.Http;
using Microsoft.Extensions.Options;

namespace HireMe.Logs;

public interface ITelegramLogService
{
    Task SendLogAsync(string message, string level);
}

public class TelegramLogService : ITelegramLogService
{
    private readonly TelegramSettings _settings;
    private readonly ILogger<TelegramLogService> _logger;

    public TelegramLogService(IOptions<TelegramSettings> settings, ILogger<TelegramLogService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendLogAsync(string message, string level)
    {
        try
        {
            if (string.IsNullOrEmpty(_settings.BotToken) || string.IsNullOrEmpty(_settings.ChatId))
            {
                _logger.LogWarning("Telegram settings are not configured. Skipping Telegram notification.");
                return;
            }

            var emoji = level switch
            {
                "Warning" => "⚠️",
                "Error" => "🚨",
                "Critical" => "🔥",
                _ => "📝"
            };

            var formattedMessage = $"{emoji} *{level.ToUpper()}* {emoji}\n\n" +
                                   $"*Time:* {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                                   $"*Message:*\n```\n{message}\n```";

            var url = $"https://api.telegram.org/bot{_settings.BotToken}/sendMessage";
            
            await url.PostJsonAsync(new
            {
                chat_id = _settings.ChatId,
                text = formattedMessage,
                parse_mode = "Markdown"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send message to Telegram");
        }
    }
}
