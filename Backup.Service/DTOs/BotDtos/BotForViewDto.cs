namespace Backup.Service.DTOs.BotDtos;

public class BotForViewDto
{
    public Guid Id { get; set; }
    public string Token { get; set; }
    public string BotName { get; set; }
    public List<string> DatabaseCreationsId { get; set; }
    public List<string> Ids { get; set; }
}