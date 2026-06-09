using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class Role : Auditble
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public ICollection<User>? UserRoles { get; set; } = new List<User>();
    public ICollection<Permission>? RolePermissions { get; set; } = new List<Permission>();
}