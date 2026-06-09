using Backup.Domain.Entitys;

namespace Backup.Service.DTOs.Permissins;

public class PermissionForViewDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public ICollection<Role> Role { get; set; } = new List<Role>();
}
