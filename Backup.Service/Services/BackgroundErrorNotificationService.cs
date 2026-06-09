using Backup.Service.IServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using Backup.Domain.Entitys;
using Microsoft.Extensions.DependencyInjection;

namespace Backup.Service.Services;

public class BackgroundErrorNotificationService : BackgroundService, IBackgroundErrorNotificationService
{
    private readonly ILogger<BackgroundErrorNotificationService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly ConcurrentQueue<ErrorNotification> _errorQueue;

    public BackgroundErrorNotificationService(
        ILogger<BackgroundErrorNotificationService> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _errorQueue = new ConcurrentQueue<ErrorNotification>();
    }

    public void QueueError(string source, Exception exception, string additionalInfo = null)
    {
        var errorNotification = new ErrorNotification
        {
            Source = source,
            Exception = exception,
            AdditionalInfo = additionalInfo,
            Timestamp = DateTime.UtcNow
        };

        _errorQueue.Enqueue(errorNotification);
        _logger.LogDebug("Error queued for Telegram notification from {Source}", source);
    }

    public void QueueCustomMessage(string message)
    {
        var errorNotification = new ErrorNotification
        {
            Source = "System",
            CustomMessage = message,
            Timestamp = DateTime.UtcNow
        };

        _errorQueue.Enqueue(errorNotification);
    }

    public async Task SendErrorNotificationAsync(string source, Exception exception, string additionalInfo = null)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var telegramService = scope.ServiceProvider.GetService<ITelegramNotificationService>();

            if (telegramService == null)
            {
                _logger.LogWarning("Telegram service not available");
                return;
            }

            var errorDetails = new ErrorDetails
            {
                Timestamp = DateTime.UtcNow,
                StatusCode = 500, // Background errors are typically 500
                Path = source,
                Method = "BACKGROUND",
                ExceptionType = exception.GetType().Name,
                Message = exception.Message + (additionalInfo != null ? $" | Info: {additionalInfo}" : ""),
                StackTrace = exception.StackTrace,
                InnerException = exception.InnerException?.Message,
                IpAddress = "System"
            };

            await telegramService.SendGlobalErrorNotificationAsync(errorDetails);

            _logger.LogDebug("Error notification sent for {Source}", source);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send error notification for {Source}", source);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Background Error Notification Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_errorQueue.TryDequeue(out var errorNotification))
                {
                    await ProcessErrorNotification(errorNotification);
                }
                else
                {
                    await Task.Delay(1000, stoppingToken); // Wait 1 second if no errors
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in BackgroundErrorNotificationService");
                await Task.Delay(5000, stoppingToken); // Wait 5 seconds on error
            }
        }
    }

    private async Task ProcessErrorNotification(ErrorNotification errorNotification)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var telegramService = scope.ServiceProvider.GetService<ITelegramNotificationService>();

            if (telegramService == null)
            {
                _logger.LogWarning("Telegram service not available");
                return;
            }

            if (!string.IsNullOrEmpty(errorNotification.CustomMessage))
            {
                await telegramService.SendGlobalNotificationAsync(errorNotification.CustomMessage);
            }
            else if (errorNotification.Exception != null)
            {
                var errorDetails = new ErrorDetails
                {
                    Timestamp = errorNotification.Timestamp,
                    StatusCode = 500, // Background errors are typically 500
                    Path = errorNotification.Source,
                    Method = "BACKGROUND",
                    ExceptionType = errorNotification.Exception.GetType().Name,
                    Message = errorNotification.Exception.Message + 
                             (errorNotification.AdditionalInfo != null ? $" | Info: {errorNotification.AdditionalInfo}" : ""),
                    StackTrace = errorNotification.Exception.StackTrace,
                    InnerException = errorNotification.Exception.InnerException?.Message,
                    IpAddress = "System"
                };

                await telegramService.SendGlobalErrorNotificationAsync(errorDetails);
            }

            _logger.LogDebug("Error notification processed for {Source}", errorNotification.Source);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process error notification for {Source}", errorNotification.Source);
        }
    }
}

public class ErrorNotification
{
    public string Source { get; set; }
    public Exception Exception { get; set; }
    public string AdditionalInfo { get; set; }
    public string CustomMessage { get; set; }
    public DateTime Timestamp { get; set; }
}