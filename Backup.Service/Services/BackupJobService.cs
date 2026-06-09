using Backup.Domain.Entitys;
using Backup.Service.IServices;
using Backup.Service.Services;
using Microsoft.Extensions.Logging;
using System.IO;
using Microsoft.Extensions.Configuration;
using Telegram.Bot.Types;

public class BackupJobService
{
    private readonly DatabaseBackupService _backupService;
    private readonly S3Service _s3Service;
    private readonly ILogger<BackupJobService> _logger;
    private readonly ITelegramNotificationService _telegramNotificationService;
    private readonly string _bucketDbKey;
    private readonly string _ServiceURL;

    public BackupJobService(
        DatabaseBackupService backupService,
        S3Service s3Service,
        ILogger<BackupJobService> logger,
        ITelegramNotificationService telegramNotificationService,
        IConfiguration configuration)
    {
        _backupService = backupService;
        _s3Service = s3Service;
        _logger = logger;
        _bucketDbKey = configuration["AesEncription:Database"];
        _ServiceURL = configuration["AWS:Service"];

        _telegramNotificationService = telegramNotificationService ?? throw new ArgumentNullException(nameof(telegramNotificationService));
    }

    public async Task BackupAndUploadAsync(DatabaseCreations db)
    {
        try
        {
            _logger.LogInformation("Starting backup for database: {Database}", db.Database);

            // 1. Create the backup file (this will send Telegram notifications)
            string filePath = await _backupService.CreateBackupAsync(db);
            _logger.LogInformation("Backup file created at: {FilePath}", filePath);

            // 2. Build S3 key
            string key = $"{AesEncryptionService.Decrypt(db.Database,_bucketDbKey)}/{Path.GetFileName(filePath)}";

            // 3. Upload to S3
            var res = await _s3Service.UploadFileWithLimitAsync(filePath, key,3);
            _logger.LogInformation("Backup uploaded to S3 with key: {Key}", key);

            // 4. Delete local backup file
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                _logger.LogInformation("Local backup file deleted: {FilePath}", filePath);
            }
            else
            {
                _logger.LogWarning("File not found when trying to delete: {FilePath}", filePath);
            }

            _logger.LogInformation("Backup completed successfully for database: {Database}", db.Database);

            string url = $"{_ServiceURL}/{AesEncryptionService.Decrypt(db.Database,_bucketDbKey)}/";
            // Send success notification to ONLY the bots configured for this database
            await _telegramNotificationService.SendBackupSuccessNotificationAsync(db, url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while processing backup for database: {Database}", db.Database);
            throw;
        }
    }
}