using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class Token : Auditble
{
    public string AccessToken { get; set; }
    public string? ResetToken { get; set; }
    public Guid UsersId { get; set; }
    public User Users { get; set; }
}