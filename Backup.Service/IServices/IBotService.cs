using System.Linq.Expressions;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.BotDtos;

namespace Backup.Service.IServices;

public interface IBotService
{
    Task<List<BotForViewDto>> GetAllAsync( Expression<Func<Bot, bool>> filter = null, string[] includes = null);

    Task<BotForViewDto> GetAsync(Expression<Func<Bot, bool>> filter, string[] includes = null);

    Task<BotForViewDto> CreateAsync(BotForCreationDto forViewDto);

    Task<bool> DeleteAsync(Expression<Func<Bot, bool>> filter);

    Task<BotForViewDto> UpdateAsync(Guid id, BotForCreationDto dto);

    Task SendMessage(Guid Id, string db);
}