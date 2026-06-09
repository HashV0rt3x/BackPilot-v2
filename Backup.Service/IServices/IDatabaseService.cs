using System.Linq.Expressions;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.DatabaseDtos;

namespace Backup.Service.IServices;

public interface IDatabaseService
{
    Task<List<DatabaseForViewDto>> GetAllAsync( Expression<Func<DatabaseCreations, bool>> filter = null, string[] includes = null);

    Task<DatabaseForViewDto> GetAsync(Expression<Func<DatabaseCreations, bool>> filter, string[] includes = null);

    Task<DatabaseForViewDto> CreateAsync(DatabaseForCreationDto dto);

    Task<bool> DeleteAsync(Expression<Func<DatabaseCreations, bool>> filter);
    Task changeUpdateTime(Guid Id);

    Task<DatabaseForViewDto> UpdateAsync(Guid id, DatabaseForCreationDto dto);
    Task<List<CronConfig>> GetCron();
    Task Backup(string Id);
}