using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class Bot : Auditble
{
    public string Token { get; set; }
    public string BotName { get; set; }
    public List<DatabaseCreations>? DatabaseCreations { get; set; }
    public List<string> Ids { get; set; }
    
    public Bot()
    {
        Ids = new List<string>();
        DatabaseCreations = new List<DatabaseCreations>();
    }
}