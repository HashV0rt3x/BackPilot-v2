using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Backup.Domain.Entitys;
using Backup.Service.Services;

namespace Backup.Service.Services;
public class TelegramNotificationService : ITelegramNotificationService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelegramNotificationService> _logger;
    private readonly string? _adminBotToken;
    private readonly long? _adminChatId;
    private readonly string? _baseUrl;

    public TelegramNotificationService(IConfiguration configuration, ILogger<TelegramNotificationService> logger)
    {
        _configuration = configuration;
        _logger = logger;

        _adminBotToken = _configuration["TelegramBot:Token"];
        _baseUrl = _configuration["TelegramBot:BaseUrl"];

        var adminChatIdString = _configuration["TelegramBot:ChatId"];
        if (long.TryParse(adminChatIdString, out var adminChatId))
        {
            _adminChatId = adminChatId;
        }
        else
        {
            _logger.LogWarning("Invalid or missing Admin Telegram ChatId in configuration");
        }
    }

    public async Task SendBackupSuccessNotificationAsync(DatabaseCreations database, string fileName)
    {
        if (database?.BotsList == null || !database.BotsList.Any())
        {
            _logger.LogInformation("No bots configured for database: {DatabaseName}", GetDatabaseName(database));
            return;
        }

        var databaseKey = _configuration["AesEncription:Database"];
        var decryptedDbName = !string.IsNullOrEmpty(database.Database) && !string.IsNullOrEmpty(databaseKey)
            ? AesEncryptionService.Decrypt(database.Database, databaseKey)
            : "Unknown Database";

        var completedMessage = _configuration["Message:Completed"] ?? "✅ DB backup completed successfully:";
        
        var message = $"🎉 <b>BACKUP SUCCESS</b>\n\n" +
                     $"{completedMessage}\n" +
                     $"📊 <b>Database:</b> <code>{decryptedDbName}</code>\n" +
                     $"📁 <b>File:</b> {fileName}\n" +
                     $"⏰ <b>Time:</b> {DateTime.UtcNow.AddHours(5):dd/MM/yyyy HH:mm:ss}";

        // Send to all bots configured for this specific database
        foreach (var bot in database.BotsList)
        {
            await SendNotificationToBotAsync(bot, message);
        }

        _logger.LogInformation("Backup success notification sent to {BotCount} bots for database: {DatabaseName}", 
            database.BotsList.Count, decryptedDbName);
    }

    public async Task SendBackupErrorNotificationAsync(DatabaseCreations database, string errorMessage)
    {
        if (database?.BotsList == null || !database.BotsList.Any())
        {
            _logger.LogInformation("No bots configured for database: {DatabaseName}", GetDatabaseName(database));
            
            // Still send to admin for critical backup failures
            await SendGlobalNotificationAsync($"💥 <b>BACKUP FAILED</b> (No bots configured)\n\n📊 <b>Database:</b> {GetDatabaseName(database)}\n💥 <b>Error:</b> <code>{TruncateMessage(errorMessage, 500)}</code>");
            return;
        }

        var databaseKey = _configuration["AesEncription:Database"];
        var decryptedDbName = !string.IsNullOrEmpty(database.Database) && !string.IsNullOrEmpty(databaseKey)
            ? AesEncryptionService.Decrypt(database.Database, databaseKey)
            : "Unknown Database";

        var errorMessagePrefix = _configuration["Message:Error"] ?? "❌ DB backup failed:";
        
        var message = $"💥 <b>BACKUP FAILED</b>\n\n" +
                     $"{errorMessagePrefix}\n" +
                     $"📊 <b>Database:</b> <code>{decryptedDbName}</code>\n" +
                     $"💥 <b>Error:</b> <code>{TruncateMessage(errorMessage, 500)}</code>\n" +
                     $"⏰ <b>Time:</b> {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC";

        // Send to all bots configured for this specific database
        foreach (var bot in database.BotsList)
        {
            await SendNotificationToBotAsync(bot, message);
        }

        // Also send to admin for backup failures
        await SendGlobalNotificationAsync($"🚨 <b>BACKUP FAILURE ALERT</b>\n\n📊 <b>Database:</b> <code>{decryptedDbName}</code>\n💥 <b>Error:</b> <code>{TruncateMessage(errorMessage, 300)}</code>\n👥 <b>Notified:</b> {database.BotsList.Count} bot(s)");

        _logger.LogInformation("Backup error notification sent to {BotCount} bots for database: {DatabaseName}", 
            database.BotsList.Count, decryptedDbName);
    }

    public async Task SendNotificationToBotAsync(Bot bot, string message)
    {
        if (bot == null)
        {
            _logger.LogWarning("Bot is null, cannot send notification");
            return;
        }

        try
        {
            var botKey = _configuration["AesEncription:Bot"];
            if (string.IsNullOrEmpty(botKey))
            {
                _logger.LogError("Bot encryption key not found in configuration");
                return;
            }

            var decryptedToken = AesEncryptionService.Decrypt(bot.Token, botKey);
            var botClient = CreateBotClient(decryptedToken);

            if (bot.Ids == null || !bot.Ids.Any())
            {
                _logger.LogWarning("No chat IDs configured for bot: {BotName}", bot.BotName);
                return;
            }

            foreach (var chatIdString in bot.Ids)
            {
                if (long.TryParse(chatIdString, out var chatId))
                {
                    try
                    {
                        await botClient.SendMessage(
                            chatId: chatId, 
                            text: message, 
                            parseMode: Telegram.Bot.Types.Enums.ParseMode.Html
                        );
                        
                        _logger.LogDebug("Message sent to chat {ChatId} via bot {BotName}", chatId, bot.BotName);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to send message to chat {ChatId} via bot {BotName}", chatId, bot.BotName);
                    }
                }
                else
                {
                    _logger.LogWarning("Invalid chat ID format: {ChatId} for bot {BotName}", chatIdString, bot.BotName);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send notification via bot: {BotName}", bot.BotName);
        }
    }

    public async Task SendGlobalErrorNotificationAsync(ErrorDetails errorDetails)
    {
        if (!IsAdminConfigured()) return;

        try
        {
            var botClient = CreateBotClient(_adminBotToken!);
            
            var severity = GetErrorSeverity(errorDetails.StatusCode);
            var icon = GetErrorIcon(errorDetails.StatusCode);
            
            var message = $"{icon} <b>{severity} ERROR</b>\n\n" +
                         $"🚨 <b>Status:</b> {errorDetails.StatusCode}\n" +
                         $"🎯 <b>Path:</b> <code>{errorDetails.Path}</code>\n" +
                         $"📡 <b>Method:</b> <code>{errorDetails.Method}</code>\n" +
                         $"🔍 <b>Type:</b> <code>{errorDetails.ExceptionType}</code>\n" +
                         $"💬 <b>Message:</b> <code>{TruncateMessage(errorDetails.Message, 300)}</code>\n";

            if (!string.IsNullOrEmpty(errorDetails.InnerException))
            {
                message += $"🔗 <b>Inner:</b> <code>{TruncateMessage(errorDetails.InnerException, 200)}</code>\n";
            }

            message += $"🌐 <b>IP:</b> <code>{errorDetails.IpAddress ?? "Unknown"}</code>\n" +
                      $"⏰ <b>Time:</b> {errorDetails.Timestamp:yyyy-MM-dd HH:mm:ss} UTC";

            await botClient.SendMessage(
                chatId: _adminChatId!.Value, 
                text: message, 
                parseMode: Telegram.Bot.Types.Enums.ParseMode.Html
            );

            // Send stack trace as a separate message if it's a serious error
            if (errorDetails.StatusCode >= 500 && !string.IsNullOrEmpty(errorDetails.StackTrace))
            {
                var stackTraceMessage = $"📚 <b>STACK TRACE</b>\n\n" +
                                       $"<code>{TruncateMessage(errorDetails.StackTrace, 3500)}</code>";

                await botClient.SendMessage(
                    chatId: _adminChatId!.Value, 
                    text: stackTraceMessage, 
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html
                );
            }
            
            _logger.LogInformation("Global error notification sent for {StatusCode} error on {Path}", 
                errorDetails.StatusCode, errorDetails.Path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send global error notification");
        }
    }

    public async Task SendGlobalNotificationAsync(string message)
    {
        if (!IsAdminConfigured()) return;

        try
        {
            var botClient = CreateBotClient(_adminBotToken!);
            
            var notification = $"📢 <b>SYSTEM NOTIFICATION</b>\n\n" +
                             $"{message}\n\n" +
                             $"⏰ <b>Time:</b> {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC";

            await botClient.SendMessage(
                chatId: _adminChatId!.Value, 
                text: notification, 
                parseMode: Telegram.Bot.Types.Enums.ParseMode.Html
            );
            
            _logger.LogInformation("Global notification sent: {Message}", message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send global notification");
        }
    }

    private TelegramBotClient CreateBotClient(string token)
    {
        if (!string.IsNullOrEmpty(_baseUrl))
        {
            var options = new TelegramBotClientOptions(token, _baseUrl);
            return new TelegramBotClient(options);
        }
        return new TelegramBotClient(token);
    }

    private bool IsAdminConfigured()
    {
        return !string.IsNullOrEmpty(_adminBotToken) && _adminChatId.HasValue;
    }

    private string GetDatabaseName(DatabaseCreations database)
    {
        if (database == null) return "Unknown";
        
        try
        {
            var databaseKey = _configuration["AesEncription:Database"];
            if (!string.IsNullOrEmpty(database.Database) && !string.IsNullOrEmpty(databaseKey))
            {
                return AesEncryptionService.Decrypt(database.Database, databaseKey);
            }
        }
        catch
        {
            // Ignore decryption errors
        }
        
        return "Unknown Database";
    }

    private string GetErrorSeverity(int statusCode)
    {
        return statusCode switch
        {
            >= 500 => "CRITICAL",
            >= 400 => "WARNING", 
            _ => "INFO"
        };
    }

    private string GetErrorIcon(int statusCode)
    {
        return statusCode switch
        {
            >= 500 => "🔥",
            >= 400 => "⚠️",
            _ => "ℹ️"
        };
    }

    private string TruncateMessage(string message, int maxLength)
    {
        if (string.IsNullOrEmpty(message) || message.Length <= maxLength)
            return message ?? "";

        return message.Substring(0, maxLength - 3) + "...";
    }
}