namespace Backup.Domain.Entitys;

public class SystemStatistics
{
    public DateTime Timestamp { get; set; }
    public string ServerName { get; set; }
    public string OperatingSystem { get; set; }
    public double CpuUsagePercent { get; set; }
    public long MemoryUsageMB { get; set; }
    public long TotalMemoryMB { get; set; }
    public double DiskUsagePercent { get; set; }
    public double DiskFreeGB { get; set; }
    public double DiskTotalGB { get; set; }
    public int ProcessCount { get; set; }
    public long UptimeHours { get; set; }
}