using Backup.Domain.Entitys;

public interface ITelegramNotificationService
{
    // Database-specific notifications
    Task SendBackupSuccessNotificationAsync(DatabaseCreations database, string fileName);
    Task SendBackupErrorNotificationAsync(DatabaseCreations database, string errorMessage);
    
    // Global notifications (admin only)
    Task SendGlobalErrorNotificationAsync(ErrorDetails errorDetails);
    Task SendGlobalNotificationAsync(string message);
    
    // Send to specific bot
    Task SendNotificationToBotAsync(Bot bot, string message);
}