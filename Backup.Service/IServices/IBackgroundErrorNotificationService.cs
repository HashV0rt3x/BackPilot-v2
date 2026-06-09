namespace Backup.Service.IServices;

public interface IBackgroundErrorNotificationService
{
    void QueueError(string source, Exception exception, string additionalInfo = null);
    void QueueCustomMessage(string message);
    Task SendErrorNotificationAsync(string source, Exception exception, string additionalInfo = null);
}