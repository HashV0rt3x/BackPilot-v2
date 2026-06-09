using Backup.Domain.Commons;
using Backup.Domain.Enums;

namespace Backup.Domain.Entitys;

public class DatabaseCreations : Auditble
{
    public string Host { get; set; }
    public string Database { get; set; }
    public string Port { get; set; }
    public string User { get; set; }
    public string DbPassword { get; set; }
    public DbType DbTypes { get; set; }
    public int DayOffset { get; set; }         // Masalan: 0 — bugun, 2 — ikki kundan keyin
    public TimeSpan TimeOfDay { get; set; }  
    public List<Bot>? BotsList { get; set; }
    public List<Log>? LogsList { get; set; }
    public DateTime? LastBackupDate { get; set; }
    public DatabaseCreations()
    {
        LogsList = new List<Log>();
        BotsList = new List<Bot>();
    }
}