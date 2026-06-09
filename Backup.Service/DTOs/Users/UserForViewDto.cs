namespace Backup.Service.DTOs.Users;

public class UserForViewDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; }
    public Guid RoleId { get; set; }
    public string RoleName { get; set; }
    public string Email { get; set; } = null!;
    //public DateTime LastActivated { get; set; } = DateTime.UtcNow;
}
