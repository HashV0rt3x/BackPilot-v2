using Backup.Service.IServices;
using Backup.Service.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Backup.Domain.Entitys;

namespace Backup.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class SystemHealthController : ControllerBase
{
    private readonly ITelegramNotificationService _telegramService;
    private readonly ILogger<SystemHealthController> _logger;

    public SystemHealthController(
        ITelegramNotificationService telegramService,
        ILogger<SystemHealthController> logger)
    {
        _telegramService = telegramService;
        _logger = logger;
    }

    [HttpGet("status")]
    public async Task<IActionResult> GetSystemStatus()
    {
        try
        {
            var stats = await GetCurrentSystemStats();
            return Ok(new
            {
                Status = "Healthy",
                Timestamp = DateTime.UtcNow,
                ServerInfo = new
                {
                    Name = Environment.MachineName,
                    OS = RuntimeInformation.OSDescription,
                    Framework = RuntimeInformation.FrameworkDescription,
                    Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
                    UptimeHours = Environment.TickCount64 / (1000 * 60 * 60)
                },
                Performance = new
                {
                    CpuUsagePercent = stats.CpuUsagePercent,
                    MemoryUsageMB = stats.MemoryUsageMB,
                    TotalMemoryMB = stats.TotalMemoryMB,
                    DiskUsagePercent = stats.DiskUsagePercent,
                    DiskFreeGB = stats.DiskFreeGB,
                    ProcessCount = stats.ProcessCount
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get system status");
            return StatusCode(500, new { Error = "Failed to get system status", Message = ex.Message });
        }
    }

    [HttpPost("test-alert")]
    public async Task<IActionResult> SendTestAlert()
    {
        try
        {
            await _telegramService.SendGlobalNotificationAsync(
                "🧪 <b>TEST SYSTEM ALERT</b>\n\n" +
                "This is a test notification from the System Health API.\n\n" +
                $"🖥️ <b>Server:</b> {Environment.MachineName}\n" +
                $"⏰ <b>Time:</b> {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC"
            );

            return Ok(new { Message = "Test alert sent successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send test alert");
            return StatusCode(500, new { Error = "Failed to send test alert", Message = ex.Message });
        }
    }

    [HttpPost("force-health-report")]
    public async Task<IActionResult> SendHealthReport()
    {
        try
        {
            var stats = await GetCurrentSystemStats();
            
            var healthStatus = "🟢 HEALTHY";
            if (stats.CpuUsagePercent > 80 || stats.MemoryUsageMB > 1024 || stats.DiskUsagePercent > 85)
            {
                healthStatus = "🟡 ATTENTION NEEDED";
            }
            if (stats.CpuUsagePercent > 95 || stats.DiskUsagePercent > 95)
            {
                healthStatus = "🔴 CRITICAL";
            }

            var report = $"📋 <b>ON-DEMAND HEALTH REPORT</b>\n\n" +
                        $"🖥️ <b>Server:</b> {stats.ServerName}\n" +
                        $"💻 <b>OS:</b> {stats.OperatingSystem}\n" +
                        $"🕐 <b>Uptime:</b> {stats.UptimeHours} hours\n" +
                        $"📈 <b>Status:</b> {healthStatus}\n\n" +
                        $"📊 <b>Current Metrics:</b>\n" +
                        $"• 🔥 CPU: {stats.CpuUsagePercent:F1}%\n" +
                        $"• 🧠 Memory: {stats.MemoryUsageMB}MB / {stats.TotalMemoryMB}MB\n" +
                        $"• 💽 Disk: {stats.DiskUsagePercent:F1}% ({stats.DiskFreeGB:F1}GB free)\n" +
                        $"• ⚙️ Processes: {stats.ProcessCount}";

            await _telegramService.SendGlobalNotificationAsync(report);

            return Ok(new { Message = "Health report sent successfully", Stats = stats });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send health report");
            return StatusCode(500, new { Error = "Failed to send health report", Message = ex.Message });
        }
    }

    [HttpGet("processes")]
    public IActionResult GetTopProcesses()
    {
        try
        {
            var processes = Process.GetProcesses()
                .Where(p => !p.HasExited)
                .OrderByDescending(p => p.WorkingSet64)
                .Take(10)
                .Select(p => new
                {
                    Name = p.ProcessName,
                    Id = p.Id,
                    MemoryMB = p.WorkingSet64 / (1024 * 1024),
                    CpuTime = p.TotalProcessorTime.TotalSeconds,
                    StartTime = p.StartTime
                })
                .ToList();

            return Ok(new
            {
                TopProcessesByMemory = processes,
                TotalProcesses = Process.GetProcesses().Length,
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get process information");
            return StatusCode(500, new { Error = "Failed to get process information", Message = ex.Message });
        }
    }

    [HttpGet("disk-info")]
    public IActionResult GetDiskInfo()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.IsReady)
                .Select(d => new
                {
                    Name = d.Name,
                    Type = d.DriveType.ToString(),
                    FileSystem = d.DriveFormat,
                    TotalSizeGB = Math.Round((double)d.TotalSize / (1024 * 1024 * 1024), 2),
                    FreeSpaceGB = Math.Round((double)d.AvailableFreeSpace / (1024 * 1024 * 1024), 2),
                    UsedSpaceGB = Math.Round((double)(d.TotalSize - d.AvailableFreeSpace) / (1024 * 1024 * 1024), 2),
                    UsedPercent = Math.Round((double)(d.TotalSize - d.AvailableFreeSpace) / d.TotalSize * 100, 1)
                })
                .ToList();

            return Ok(new
            {
                Drives = drives,
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get disk information");
            return StatusCode(500, new { Error = "Failed to get disk information", Message = ex.Message });
        }
    }

    [HttpPost("simulate-high-cpu")]
    public async Task<IActionResult> SimulateHighCpu([FromQuery] int durationSeconds = 30)
    {
        if (durationSeconds > 300) // Max 5 minutes
            return BadRequest("Duration cannot exceed 300 seconds");

        try
        {
            _ = Task.Run(async () =>
            {
                var endTime = DateTime.UtcNow.AddSeconds(durationSeconds);
                var tasks = new List<Task>();

                // Create CPU-intensive tasks on multiple threads
                for (int i = 0; i < Environment.ProcessorCount; i++)
                {
                    tasks.Add(Task.Run(() =>
                    {
                        while (DateTime.UtcNow < endTime)
                        {
                            // CPU-intensive work
                            Math.Sqrt(DateTime.UtcNow.Ticks);
                        }
                    }));
                }

                await Task.WhenAll(tasks);
                
                await _telegramService.SendGlobalNotificationAsync(
                    $"🧪 CPU simulation completed after {durationSeconds} seconds"
                );
            });

            await _telegramService.SendGlobalNotificationAsync(
                $"🧪 Starting CPU simulation for {durationSeconds} seconds - This will trigger high CPU alerts"
            );

            return Ok(new { Message = $"CPU simulation started for {durationSeconds} seconds" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to simulate high CPU");
            return StatusCode(500, new { Error = "Failed to simulate high CPU", Message = ex.Message });
        }
    }

    private async Task<SystemStatistics> GetCurrentSystemStats()
    {
        var currentProcess = Process.GetCurrentProcess();
        
        return new SystemStatistics
        {
            Timestamp = DateTime.UtcNow,
            ServerName = Environment.MachineName,
            OperatingSystem = RuntimeInformation.OSDescription,
            CpuUsagePercent = await GetSimpleCpuUsage(),
            MemoryUsageMB = currentProcess.WorkingSet64 / (1024 * 1024),
            TotalMemoryMB = GetTotalMemory(),
            DiskUsagePercent = GetDiskUsagePercent(),
            DiskFreeGB = GetDiskFreeSpace(),
            ProcessCount = Process.GetProcesses().Length,
            UptimeHours = Environment.TickCount64 / (1000 * 60 * 60)
        };
    }

    private async Task<double> GetSimpleCpuUsage()
    {
        try
        {
            var startTime = DateTime.UtcNow;
            var startCpuUsage = Process.GetCurrentProcess().TotalProcessorTime;
            
            await Task.Delay(1000);
            
            var endTime = DateTime.UtcNow;
            var endCpuUsage = Process.GetCurrentProcess().TotalProcessorTime;
            
            var cpuUsedMs = (endCpuUsage - startCpuUsage).TotalMilliseconds;
            var totalMsPassed = (endTime - startTime).TotalMilliseconds;
            var cpuUsageTotal = cpuUsedMs / (Environment.ProcessorCount * totalMsPassed);
            
            return Math.Max(0, Math.Min(100, cpuUsageTotal * 100));
        }
        catch
        {
            return 0;
        }
    }

    private long GetTotalMemory()
    {
        try
        {
            var gcInfo = GC.GetGCMemoryInfo();
            return gcInfo.TotalAvailableMemoryBytes / (1024 * 1024);
        }
        catch
        {
            return 0;
        }
    }

    private double GetDiskUsagePercent()
    {
        try
        {
            var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);
            if (drive != null)
            {
                var usedSpace = drive.TotalSize - drive.AvailableFreeSpace;
                return (double)usedSpace / drive.TotalSize * 100;
            }
        }
        catch
        {
            // Ignore errors
        }
        return 0;
    }

    private double GetDiskFreeSpace()
    {
        try
        {
            var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);
            return drive != null ? (double)drive.AvailableFreeSpace / (1024 * 1024 * 1024) : 0;
        }
        catch
        {
            return 0;
        }
    }
}