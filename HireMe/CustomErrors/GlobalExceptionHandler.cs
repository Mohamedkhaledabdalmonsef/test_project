using HireMe.Logs;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HireMe.CustomErrors
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger _logger;
        private readonly ITelegramLogService _telegramLogService;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, ITelegramLogService telegramLogService)
        {
            _logger = logger;
            _telegramLogService = telegramLogService;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            _logger.LogError(exception, "Something Went Wrong : {Message}", exception.Message);

            // Send exception details to Telegram
            var errorMessage = $"Endpoint: {httpContext.Request.Method} {httpContext.Request.Path}\n" +
                               $"Exception Type: {exception.GetType().Name}\n" +
                               $"Message: {exception.Message}\n" +
                               $"StackTrace: {exception.StackTrace}";

            // Fire and forget - don't wait for Telegram to prevent blocking the response
            _ = Task.Run(async () =>
            {
                try
                {
                    await _telegramLogService.SendLogAsync(errorMessage, "Error");
                }
                catch (Exception telegramEx)
                {
                    // Log the failure to send to Telegram
                    _logger.LogWarning(telegramEx, "Failed to send error log to Telegram: {TelegramError}", telegramEx.Message);
                }
            }, cancellationToken);

            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "InternalServerError",
                Type = "https://datatracker.ietf.org/doc/html/rfc9110#name-500-internal-server-error"
            };
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

            return true;
        }
    }
}
