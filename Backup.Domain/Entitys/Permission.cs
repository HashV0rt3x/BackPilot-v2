using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class Permission : Auditble
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public ICollection<Role>? Role { get; set; } = new List<Role>();
}