namespace Backup.Service.DTOs.BotDtos;

public class BotForCreationDto
{
    public string Token { get; set; }
    public List<string> Ids { get; set; }
    public List<Guid> DatabaseCreationsId { get; set; }

}