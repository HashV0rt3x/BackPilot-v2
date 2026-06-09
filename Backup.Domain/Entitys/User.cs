using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class User : Auditble
{
    public string FullName { get; set; }
    public string PasswordHash { get; set; } = null!;
    public string Email { get; set; } = null!;
    public Guid RoleId { get; set; }
    public Role? Role { get; set; }
    //public long? FullFilesId { get; set; }
    //public FullFile? FullFiles { get; set; }
}