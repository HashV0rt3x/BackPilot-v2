using Backup.Database.IRepositorys;
using Backup.Domain.Entitys;
using Backup.Service.IServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using Backup.Service.Services;

public class BackupTriggerService
{
    private readonly ILogger<BackupTriggerService> _logger;
    private readonly IGenericRepository<DatabaseCreations> _repository;
    private readonly BackupJobService _backupJobService;

    public BackupTriggerService(
        ILogger<BackupTriggerService> logger,
        IGenericRepository<DatabaseCreations> repository,
        BackupJobService backupJobService)
    {
        _logger = logger;
        _repository = repository;
        _backupJobService = backupJobService;
    }

    public async Task<bool> TriggerBackupAsync(Guid databaseId)
    {
        try
        {
            var entity = await _repository.GetAsync(
                d => d.Id == databaseId,
                includes: new[] { "BotsList" }
            );

            if (entity == null)
            {
                _logger.LogWarning("No database found with ID: {Id}", databaseId);
                return false;
            }

            await _backupJobService.BackupAndUploadAsync(entity);

            _logger.LogInformation("Manual backup triggered for database: {Database}", databaseId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to manually trigger backup for database: {Database}", databaseId);
            return false;
        }
    }
}
