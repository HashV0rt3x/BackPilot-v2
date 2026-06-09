using System.Linq.Expressions;
using AutoMapper;
using Backup.Database.IRepositorys;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.DatabaseDtos;
using Backup.Service.Exceptions;
using Backup.Service.IServices;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Backup.Service.Services;

public class DatabaseService : IDatabaseService
{
    private readonly IGenericRepository<DatabaseCreations> _dbRepository;
    private readonly IConfiguration _configuration;
    private readonly BackupJobService _backupJobService;
    private readonly string _pass;
    private readonly IMapper _mapper;
    private readonly ILogger<DatabaseService> _logger;
    private IDatabaseService _databaseServiceImplementation;

    public DatabaseService(
        IGenericRepository<DatabaseCreations> dbRepository,
        IMapper mapper,
        IConfiguration configuration,
        BackupJobService backupJobService,
        ILogger<DatabaseService> logger)
    {
        _dbRepository = dbRepository;
        _mapper = mapper;
        _configuration = configuration.GetSection("AesEncription");
        _pass = _configuration["Database"];
        _backupJobService = backupJobService;
        _logger = logger;
    }

    public async Task<List<DatabaseForViewDto>> GetAllAsync(Expression<Func<DatabaseCreations, bool>> filter = null, string[] includes = null)
    {
        _logger.LogInformation("Fetching all databases...");
        var dbs = _dbRepository.GetAll(filter, includes);
        var dbDtos = _mapper.Map<List<DatabaseForViewDto>>(dbs).ToList();

        foreach (var dto in dbDtos)
        {
            dto.Host = AesEncryptionService.Decrypt(dto.Host, _pass);
            dto.Database = AesEncryptionService.Decrypt(dto.Database, _pass);
        }
        
        _logger.LogInformation("{Count} databases fetched.", dbDtos.Count);
        return dbDtos;
    }

    public async Task<DatabaseForViewDto> GetAsync(Expression<Func<DatabaseCreations, bool>> filter, string[] includes = null)
    {
        _logger.LogInformation("Fetching database with filter...");

        var db = await _dbRepository.GetAsync(filter, includes);
        if (db == null)
        {
            _logger.LogWarning("Database not found for filter.");
            throw new HttpStatusCodeException(404, "Database not found");
        }
        
        db.Host = AesEncryptionService.Decrypt(db.Host, _pass);
        db.Database = AesEncryptionService.Decrypt(db.Database, _pass);
        db.User = AesEncryptionService.Decrypt(db.User, _pass);
        db.DbPassword = AesEncryptionService.Decrypt(db.DbPassword, _pass);
        
        
        return _mapper.Map<DatabaseForViewDto>(db);
    }

    public async Task<DatabaseForViewDto> CreateAsync(DatabaseForCreationDto dto)
    {
        _logger.LogInformation("Creating new database entry for: {DbName}", dto.Database);

        bool test = await TestConnectionAsync(dto);
        if (!test)
        {
            _logger.LogWarning("Connection test failed for database: {DbName}", dto.Database);
            throw new HttpStatusCodeException(404, "Database connection refused");
        }

        dto.Host = AesEncryptionService.Encrypt(dto.Host, _pass);
        dto.User = AesEncryptionService.Encrypt(dto.User, _pass);
        dto.DbPassword = AesEncryptionService.Encrypt(dto.DbPassword, _pass);
        dto.Database = AesEncryptionService.Encrypt(dto.Database, _pass);

        var entity = _mapper.Map<DatabaseCreations>(dto);

        await _dbRepository.CreateAsync(entity);
        await _dbRepository.SaveChangesAsync();
        
        dto.Host = AesEncryptionService.Decrypt(dto.Host, _pass);
        dto.Database = AesEncryptionService.Decrypt(dto.Database, _pass);


        _logger.LogInformation("Database successfully created: {DbName}", dto.Database);
        return _mapper.Map<DatabaseForViewDto>(entity);
    }

    public async Task<bool> DeleteAsync(Expression<Func<DatabaseCreations, bool>> filter)
    {
        _logger.LogInformation("Attempting to delete database...");

        var db = await _dbRepository.GetAsync(filter);
        if (db == null)
        {
            _logger.LogWarning("Database not found for deletion.");
            throw new HttpStatusCodeException(404, "Database not found");
        }

        db.DeletedBy = Guid.NewGuid(); // This should probably be the logged-in user ID
        await _dbRepository.DeleteAsync(db);
        await _dbRepository.SaveChangesAsync();
        db.Host = AesEncryptionService.Decrypt(db.Host, _pass);
        db.Database = AesEncryptionService.Decrypt(db.Database, _pass);

        _logger.LogInformation("Database deleted successfully: {Id}", db.Id);
        return true;
    }

    public async Task changeUpdateTime(Guid Id)
    {
        _logger.LogInformation("Updating LastBackupDate for database: {Id}", Id);

        var db = await _dbRepository.GetAsync(d => d.Id == Id);
        if (db == null)
        {
            _logger.LogWarning("Database not found for update time change.");
            throw new HttpStatusCodeException(404, "Database is not exist");
        }

        db.LastBackupDate = DateTime.UtcNow;
        _dbRepository.Update(db);
        await _dbRepository.SaveChangesAsync();

        _logger.LogInformation("LastBackupDate updated for database: {Id}", db.Id);
    }

    public async Task<DatabaseForViewDto> UpdateAsync(Guid id, DatabaseForCreationDto dto)
    {
        _logger.LogInformation("Updating database: {Id}", id);

        var db = await _dbRepository.GetAsync(d => d.Id == id);
        if (db == null)
        {
            _logger.LogWarning("Database not found for update: {Id}", id);
            throw new HttpStatusCodeException(404, "Database is not exist");
        }

        bool test = await TestConnectionAsync(dto);
        if (!test)
        {
            _logger.LogWarning("Connection test failed during update for: {DbName}", dto.Database);
            throw new HttpStatusCodeException(404, "Database connection refused");
        }

        dto.Host = AesEncryptionService.Encrypt(dto.Host, _pass);
        dto.User = AesEncryptionService.Encrypt(dto.User, _pass);
        dto.DbPassword = AesEncryptionService.Encrypt(dto.DbPassword, _pass);
        dto.Database = AesEncryptionService.Encrypt(dto.Database, _pass);

        _mapper.Map(dto, db);
        db.UpdatedAt = DateTime.UtcNow;
        db.UpdatedBy = Guid.NewGuid(); // Should be current user ID

        _dbRepository.Update(db);
        await _dbRepository.SaveChangesAsync();
        
        db.Host = AesEncryptionService.Decrypt(db.Host, _pass);
        db.Database = AesEncryptionService.Decrypt(db.Database, _pass);

        _logger.LogInformation("Database updated successfully: {Id}", db.Id);
        return _mapper.Map<DatabaseForViewDto>(db);
    }

    protected async Task<bool> TestConnectionAsync(DatabaseForCreationDto dto)
    {
        try
        {
            var connectionString = $"Host={dto.Host}:{dto.Port};Username={dto.User};Password={dto.DbPassword};Database={dto.Database};Timeout=5";
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync();
            await conn.CloseAsync();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to database: {DbName}", dto.Database);
            return false;
        }
    }

    public async Task<List<CronConfig>> GetCron()
    {
        //_logger.LogInformation("Generating cron config list...");
        var all = _dbRepository.GetAll();

        var configs = all.Select(c => new CronConfig
        {
            Id = c.Id,
            Name = c.Database,
            Con = $"{c.TimeOfDay.Minutes} {c.TimeOfDay.Hours} * * *"
        }).ToList();

        //_logger.LogInformation("{Count} cron configs generated.", configs.Count);
        return configs;
    }

    public async Task Backup(string id)
    {
        _logger.LogInformation("Running backup for database: {Id}", id);

        var db = await _dbRepository.GetAsync(d => d.Id == Guid.Parse(id), includes: ["BotsList"]);
        if (db == null)
        {
            _logger.LogWarning("Database not found for backup: {Id}", id);
            throw new HttpStatusCodeException(404, "Database not found");
        }

        db.Host = AesEncryptionService.Decrypt(db.Host, _pass);
        db.User = AesEncryptionService.Decrypt(db.User, _pass);
        db.DbPassword = AesEncryptionService.Decrypt(db.DbPassword, _pass);
        db.Database = AesEncryptionService.Decrypt(db.Database, _pass);

        await _backupJobService.BackupAndUploadAsync(db);

        _logger.LogInformation("Backup completed for database: {Id}", id);
    }
}