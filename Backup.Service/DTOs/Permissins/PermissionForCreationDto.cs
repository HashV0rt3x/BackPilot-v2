namespace Backup.Service.DTOs.Permissins;

public class PermissionForCreationDto
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public DateTime? CreatedAt { get; set; } 

}
