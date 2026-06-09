using Backup.Service.DTOs.TokenDtos;

namespace Backup.Service.IServices;

public interface IAuthService
{
    ValueTask<TokenForViewDto> GenerateToken(string email, string password);
    ValueTask<string> RestartToken(string token);
    ValueTask<Dictionary<string, Dictionary<string, bool>>> GetPermissinWithToken(string token);

}