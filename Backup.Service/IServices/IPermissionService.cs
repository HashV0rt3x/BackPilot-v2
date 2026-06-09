using System.Linq.Expressions;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.Permissins;

namespace Backup.Service.IServices;

public interface IPermissionService
{
    Task<Dictionary<string, Dictionary<string, bool>>> GetAllAsync(Expression<Func<Permission, bool>> filter = null, string[] includes = null);
    Task<object> GetAsync(Expression<Func<Permission, bool>> filter = null, string[] includes = null);
    Task<PermissionForViewDto> CreateAsync(PermissionForCreationDto dto);
    Task<bool> DeleteAsync(Expression<Func<Permission, bool>> filter);
    Task<PermissionForViewDto> UpdateAsync(Guid id, PermissionForUpdateDto dto);
    Task<Dictionary<string, Dictionary<string, bool>>> GetPermissionsAsync(List<string> allowedPermissions);
}
