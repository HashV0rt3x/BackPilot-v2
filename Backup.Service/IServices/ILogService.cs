using System.Linq.Expressions;
using Backup.Domain.Configurations;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.LogDtos;

namespace Backup.Service.IServices;

public interface ILogService
{
    Task LogAsync(
        string action,
        string tableName,
        string performedBy,
        string description,
        string method,
        string ipAddress = null
    );
    Task ErrorLogAsync(Exception ex, string path, string method, string performedBy = "System", string ipAddress = null);

    Task<PagedResult<LogDto>> GetAllAsync(
        PaginationParams @params,
        Expression<Func<Log, bool>> filter = null,
        string[] includes = null
    );

    Task<LogDto> CreateAsync(LogDto dto);
}