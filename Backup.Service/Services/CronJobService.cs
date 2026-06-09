using Backup.Service.IServices;
using Cronos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Backup.Database.IRepositorys;
using Backup.Domain.Entitys;
using Backup.Service.Services;
using Microsoft.Extensions.Configuration;

public class CronJobService : BackgroundService
{
    private readonly ILogger<CronJobService> _logger;
    private readonly IServiceProvider _serviceProvider;

    private readonly List<(CronConfig Config, CronExpression Expression, DateTimeOffset? Next)> _cronStates;

    public CronJobService(
        ILogger<CronJobService> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _cronStates = new();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("CronJobService started with dynamic DB scheduler.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTimeOffset.Now;

                // Bazadan cron konfiguratsiyalarni olish uchun scope
                using var scope = _serviceProvider.CreateScope();

                var dbRepository =
                    scope.ServiceProvider
                        .GetRequiredService<
                            IGenericRepository<DatabaseCreations>>(); // o‘zingizning DB model nomini yozing
                var backupJobService = scope.ServiceProvider.GetRequiredService<BackupJobService>();
                var botService = scope.ServiceProvider.GetRequiredService<IBotService>();
                //var pass = scope.ServiceProvider.GetRequiredService<IPasswordProvider>(); // parolni olish uchun service (agar bo‘lsa)

                var databaseService = scope.ServiceProvider.GetRequiredService<IDatabaseService>();

                var cronConfigs = await databaseService.GetCron();
                UpdateCronStates(cronConfigs, now);

                foreach (var (config, expr, next) in _cronStates.ToList())
                {
                    if (next.HasValue && next.Value <= now)
                    {
                        try
                        {
                            Console.WriteLine(config.Name);
                            var entity = await dbRepository.GetAsync(
                                item => item.Database == config.Name,
                                includes: new[] { "BotsList" }
                            );

                            if (entity == null)
                            {
                                _logger.LogWarning("No entity found with Id: {Id}", config.Name);
                                continue;
                            }
                            //
                            // string encryptionKey =
                            //     _configuration["Database"]; // agar siz `_pass` ni shu orqali olayotgan bo‘lsangiz
                            // entity.Host = AesEncryptionService.Decrypt(entity.Host, encryptionKey);
                            // entity.User = AesEncryptionService.Decrypt(entity.User, encryptionKey);
                            // entity.DbPassword = AesEncryptionService.Decrypt(entity.DbPassword, encryptionKey);
                            // entity.Database = AesEncryptionService.Decrypt(entity.Database, encryptionKey);

                            await backupJobService.BackupAndUploadAsync(entity);

                            // Botga habar yuborish (agar kerak bo‘lsa)
                            // await botService.SendMessage(Guid.Parse("0196d31d-986c-7fba-8720-7e2843b54226"), config.Name);

                            //await backupJobService.BackupAndUploadAsync(dbEntity);

                            _logger.LogInformation("Cron job '{Name}' ran at {Time}", config.Name, now);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Cron job '{Name}' execution failed", config.Name);
                        }

                        // Keyingi ish vaqtini hisoblash
                        var newNext = expr.GetNextOccurrence(now.AddSeconds(1), TimeZoneInfo.Local);
                        var index = _cronStates.FindIndex(cs => cs.Config.Id == config.Id);
                        if (index >= 0)
                            _cronStates[index] = (config, expr, newNext);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while running cron jobs.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private void UpdateCronStates(List<CronConfig> cronConfigs, DateTimeOffset now)
    {
        var newIds = cronConfigs.Select(c => c.Id).ToHashSet();

        _cronStates.RemoveAll(cs => !newIds.Contains(cs.Config.Id));

        foreach (var config in cronConfigs)
        {
            var index = _cronStates.FindIndex(cs => cs.Config.Id == config.Id);
            var expr = CronExpression.Parse(config.Con);

            if (index < 0)
            {
                var next = expr.GetNextOccurrence(now, TimeZoneInfo.Local);
                _cronStates.Add((config, expr, next));
                _logger.LogInformation("Added new cron job '{Name}' with expression '{Con}'", config.Name, config.Con);
            }
            else
            {
                if (_cronStates[index].Config.Con != config.Con)
                {
                    var next = expr.GetNextOccurrence(now, TimeZoneInfo.Local);
                    _cronStates[index] = (config, expr, next);
                    _logger.LogInformation("Updated cron job '{Name}' with new expression '{Con}'", config.Name,
                        config.Con);
                }
            }
        }
    }
    

}
