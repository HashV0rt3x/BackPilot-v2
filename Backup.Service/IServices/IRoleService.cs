using System.Linq.Expressions;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.Roles;

namespace Backup.Service.IServices;

public interface IRoleService
{
    Task<List<RoleForViewDto>> GetAllAsync( Expression<Func<Role, bool>> filter = null, string[] includes = null);
    Task<RoleForViewGetDto> GetAsync(Expression<Func<Role, bool>> filter = null, string[] includes = null);
    Task<RoleForViewDto> CreateAsync(RoleForCreationDto dto);
    Task<bool> DeleteAsync(Expression<Func<Role, bool>> filter);
    Task<RoleForViewDto> UpdateAsync(Guid id, RoleForUpdateDto dto);
}