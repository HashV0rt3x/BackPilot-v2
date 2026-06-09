using System.Diagnostics;
using Backup.Domain.Entitys;
using Backup.Service.IServices;
using Microsoft.Extensions.Configuration;

namespace Backup.Service.Services;

public class DatabaseBackupService
{
    private readonly ITelegramNotificationService _telegramNotificationService;
    private readonly IConfiguration _configuration;

    public DatabaseBackupService(ITelegramNotificationService telegramNotificationService, IConfiguration configuration)
    {
        _telegramNotificationService = telegramNotificationService ?? throw new ArgumentNullException(nameof(telegramNotificationService));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    public async Task<string> CreateBackupAsync(DatabaseCreations db)
    {
        // Validate input parameter
        if (db == null)
            throw new ArgumentNullException(nameof(db));

        try
        {
            // Get encryption keys with null checks
            var databaseKey = _configuration["AesEncription:Database"]
                ?? throw new InvalidOperationException("AesEncription:Database configuration is missing");

            // Decrypt database data using database key
            var decryptedDb = new DatabaseCreations
            {
                Host = !string.IsNullOrEmpty(db.Host) ? AesEncryptionService.Decrypt(db.Host, databaseKey) : throw new ArgumentException("Host cannot be null or empty"),
                User = !string.IsNullOrEmpty(db.User) ? AesEncryptionService.Decrypt(db.User, databaseKey) : throw new ArgumentException("User cannot be null or empty"),
                DbPassword = !string.IsNullOrEmpty(db.DbPassword) ? AesEncryptionService.Decrypt(db.DbPassword, databaseKey) : throw new ArgumentException("DbPassword cannot be null or empty"),
                Database = !string.IsNullOrEmpty(db.Database) ? AesEncryptionService.Decrypt(db.Database, databaseKey) : throw new ArgumentException("Database cannot be null or empty"),
                Port = db.Port,
                BotsList = db.BotsList // Keep the bots list for notifications
            };

            var fileName = $"{decryptedDb.Database}_{DateTime.UtcNow:dd-MM-yyyy-HHmmss}.sql";
            var filePath = Path.Combine(Path.GetTempPath(), fileName);

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = $"-c \"PGPASSWORD='{decryptedDb.DbPassword}' pg_dump -U '{decryptedDb.User}' -p {decryptedDb.Port} -h '{decryptedDb.Host}' -d '{decryptedDb.Database}' > '{filePath}'\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            // Add environment variable as backup
            process.StartInfo.Environment["PGPASSWORD"] = decryptedDb.DbPassword;

            process.Start();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                var error = await process.StandardError.ReadToEndAsync();

                // Send error notification to ONLY the bots configured for this database
                await _telegramNotificationService.SendBackupErrorNotificationAsync(db, error);

                throw new Exception($"Backup failed: {error}");
            }

            // Compress the SQL file to .tar.gz
            var archiveFileName = Path.GetFileNameWithoutExtension(filePath) + ".tar.gz";
            var archiveFilePath = Path.Combine(Path.GetTempPath(), archiveFileName);

            var tarProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = $"-c \"tar -czf '{archiveFilePath}' -C '{Path.GetDirectoryName(filePath)}' '{Path.GetFileName(filePath)}'\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            tarProcess.Start();
            await tarProcess.WaitForExitAsync();

            if (tarProcess.ExitCode != 0)
            {
                var error = await tarProcess.StandardError.ReadToEndAsync();
                throw new Exception($"Compression failed: {error}");
            }

            // Optionally delete original .sql file
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            return archiveFilePath;
        }

        catch (Exception ex)
        {
            // Send error notification to the specific database's bots (and admin)
            await _telegramNotificationService.SendBackupErrorNotificationAsync(db, ex.Message);
            
            throw; // Re-throw to maintain the original exception flow
        }
    }
}