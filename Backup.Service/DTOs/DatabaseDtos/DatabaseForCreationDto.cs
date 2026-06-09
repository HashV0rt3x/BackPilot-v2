using Backup.Domain.Entitys;
using Backup.Domain.Enums;

namespace Backup.Service.DTOs.DatabaseDtos;

public class DatabaseForCreationDto
{
    public string Port { get; set; }
    public string Host { get; set; }
    public string Database { get; set; }
    public string User { get; set; }
    public string DbPassword { get; set; }
    public DbType DbTypes { get; set; }
    public int DayOffset { get; set; }         // Masalan: 0 — bugun, 2 — ikki kundan keyin
    public TimeSpan TimeOfDay { get; set; } 
}