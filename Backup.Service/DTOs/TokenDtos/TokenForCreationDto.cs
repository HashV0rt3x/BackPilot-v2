using Backup.Domain.Entitys;

namespace Backup.Service.DTOs.TokenDtos;

public class TokenForCreationDto
{
    public string AccessToken { get; set; }
    public string? ResetToken { get; set; }
    public Guid UsersId { get; set; }
}