using System.Runtime.InteropServices;
using Backup.Service.IServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using Backup.Domain.Entitys;

namespace Backup.Service.Services;

public class SystemMonitorService : BackgroundService
{
    private readonly ITelegramNotificationService _telegramService;
    private readonly ILogger<SystemMonitorService> _logger;
    private readonly IConfiguration _configuration;
    
    // Monitoring thresholds from configuration
    private readonly double _cpuThreshold;
    private readonly long _memoryThresholdMB;
    private readonly double _diskThresholdPercent;
    private readonly int _monitoringIntervalMinutes;
    
    private DateTime _lastNotificationTime = DateTime.MinValue;
    private readonly TimeSpan _notificationCooldown = TimeSpan.FromMinutes(10); // Prevent spam
    private DateTime _lastDailyReportDate = DateTime.MinValue;

    public SystemMonitorService(
        ITelegramNotificationService telegramService,
        ILogger<SystemMonitorService> logger,
        IConfiguration configuration)
    {
        _telegramService = telegramService;
        _logger = logger;
        _configuration = configuration;
        
        // Load thresholds from configuration
        _cpuThreshold = _configuration.GetValue<double>("SystemMonitoring:CpuThresholdPercent", 80.0);
        _memoryThresholdMB = _configuration.GetValue<long>("SystemMonitoring:MemoryThresholdMB", 1024);
        _diskThresholdPercent = _configuration.GetValue<double>("SystemMonitoring:DiskThresholdPercent", 85.0);
        _monitoringIntervalMinutes = _configuration.GetValue<int>("SystemMonitoring:IntervalMinutes", 5);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("🖥️ System Monitor Service started");
        
        // Send startup notification
        await _telegramService.SendGlobalNotificationAsync("🖥️ System monitoring started - Watching CPU, Memory, and Disk usage");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var systemStats = await GetSystemStatistics();
                await CheckSystemHealth(systemStats);
                
                // Log current stats (debug level)
                _logger.LogDebug("System Stats - CPU: {Cpu:F1}%, Memory: {Memory}MB, Disk: {Disk:F1}%", 
                    systemStats.CpuUsagePercent, systemStats.MemoryUsageMB, systemStats.DiskUsagePercent);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during system monitoring");
                await _telegramService.SendGlobalNotificationAsync($"⚠️ System monitoring error: {ex.Message}");
            }

            await Task.Delay(TimeSpan.FromMinutes(_monitoringIntervalMinutes), stoppingToken);
        }
        
        await _telegramService.SendGlobalNotificationAsync("🛑 System monitoring stopped");
    }

    private async Task<SystemStatistics> GetSystemStatistics()
    {
        var stats = new SystemStatistics
        {
            Timestamp = DateTime.UtcNow,
            ServerName = Environment.MachineName,
            OperatingSystem = RuntimeInformation.OSDescription
        };

        // CPU Usage
        stats.CpuUsagePercent = await GetCpuUsageAsync();
        
        // Memory Usage
        stats.MemoryUsageMB = GetMemoryUsage();
        stats.TotalMemoryMB = GetTotalMemory();
        
        // Disk Usage
        var diskInfo = GetDiskUsage();
        stats.DiskUsagePercent = diskInfo.UsedPercent;
        stats.DiskFreeGB = diskInfo.FreeGB;
        stats.DiskTotalGB = diskInfo.TotalGB;
        
        // Process Information
        stats.ProcessCount = GetProcessCount();
        stats.UptimeHours = Environment.TickCount64 / (1000 * 60 * 60); // Convert to hours
        
        return stats;
    }

    private async Task<double> GetCpuUsageAsync()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                // Linux - read from /proc/stat
                return await GetLinuxCpuUsageAsync();
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Windows - use WMI alternative or process-based method
                return await GetWindowsCpuUsageAsync();
            }
            else
            {
                // Fallback - use Process CPU time (works on all platforms)
                return await GetProcessCpuUsageAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get CPU usage");
            return 0;
        }
    }

    private async Task<double> GetLinuxCpuUsageAsync()
    {
        try
        {
            // Read /proc/stat twice with 1 second interval
            var stat1 = await File.ReadAllTextAsync("/proc/stat");
            await Task.Delay(1000);
            var stat2 = await File.ReadAllTextAsync("/proc/stat");
            
            var cpu1 = ParseCpuLine(stat1.Split('\n')[0]);
            var cpu2 = ParseCpuLine(stat2.Split('\n')[0]);
            
            var totalDiff = cpu2.Total - cpu1.Total;
            var idleDiff = cpu2.Idle - cpu1.Idle;
            
            return totalDiff > 0 ? (double)(totalDiff - idleDiff) / totalDiff * 100 : 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Linux CPU stats from /proc/stat");
            return await GetProcessCpuUsageAsync(); // Fallback
        }
    }

    private (long Total, long Idle) ParseCpuLine(string cpuLine)
    {
        var parts = cpuLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 8) return (0, 0);
        
        var values = new List<long>();
        for (int i = 1; i < Math.Min(8, parts.Length); i++)
        {
            if (long.TryParse(parts[i], out var value))
                values.Add(value);
        }
        
        if (values.Count >= 4)
        {
            var total = values.Sum();
            var idle = values[3]; // idle time is 4th value
            return (total, idle);
        }
        
        return (0, 0);
    }

    private async Task<double> GetWindowsCpuUsageAsync()
    {
        try
        {
            // Windows alternative using PowerShell command (if available)
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-Command \"Get-WmiObject win32_processor | Measure-Object -property LoadPercentage -Average | Select-Object Average\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                await process.WaitForExitAsync();
                var output = await process.StandardOutput.ReadToEndAsync();
                
                // Parse the output to extract CPU percentage
                var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    if (line.Trim().All(char.IsDigit) && double.TryParse(line.Trim(), out var cpuPercent))
                    {
                        return cpuPercent;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get Windows CPU usage via PowerShell");
        }

        // Fallback to process-based method
        return await GetProcessCpuUsageAsync();
    }

    private async Task<double> GetProcessCpuUsageAsync()
    {
        try
        {
            // Get all processes and calculate total CPU time
            var processes = Process.GetProcesses();
            var totalCpuTime = TimeSpan.Zero;
            var validProcessCount = 0;

            foreach (var process in processes)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        totalCpuTime = totalCpuTime.Add(process.TotalProcessorTime);
                        validProcessCount++;
                    }
                }
                catch
                {
                    // Some processes may not be accessible, skip them
                }
                finally
                {
                    process.Dispose();
                }
            }

            await Task.Delay(1000);

            // Second measurement
            var processes2 = Process.GetProcesses();
            var totalCpuTime2 = TimeSpan.Zero;

            foreach (var process in processes2)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        totalCpuTime2 = totalCpuTime2.Add(process.TotalProcessorTime);
                    }
                }
                catch
                {
                    // Some processes may not be accessible, skip them
                }
                finally
                {
                    process.Dispose();
                }
            }

            var cpuTimeDiff = totalCpuTime2 - totalCpuTime;
            var cpuUsage = cpuTimeDiff.TotalMilliseconds / (1000 * Environment.ProcessorCount) * 100;

            return Math.Max(0, Math.Min(100, cpuUsage));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to calculate process CPU usage");
            return 0;
        }
    }

    private long GetMemoryUsage()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return GetLinuxMemoryUsage();
            }
            else
            {
                // Fallback - current process memory usage
                using var currentProcess = Process.GetCurrentProcess();
                return currentProcess.WorkingSet64 / (1024 * 1024);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get memory usage");
            return 0;
        }
    }

    private long GetLinuxMemoryUsage()
    {
        try
        {
            var memInfo = File.ReadAllText("/proc/meminfo");
            var lines = memInfo.Split('\n');
            
            long memTotal = 0, memFree = 0, buffers = 0, cached = 0;
            
            foreach (var line in lines)
            {
                if (line.StartsWith("MemTotal:"))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var value))
                        memTotal = value;
                }
                else if (line.StartsWith("MemFree:"))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var value))
                        memFree = value;
                }
                else if (line.StartsWith("Buffers:"))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var value))
                        buffers = value;
                }
                else if (line.StartsWith("Cached:"))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var value))
                        cached = value;
                }
            }
            
            // Calculate used memory (excluding buffers and cache)
            var memUsed = memTotal - memFree - buffers - cached;
            return memUsed / 1024; // Convert KB to MB
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Linux memory info");
            return 0;
        }
    }

    private long GetTotalMemory()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                // Linux - read from /proc/meminfo
                var memInfo = File.ReadAllText("/proc/meminfo");
                var memTotalLine = memInfo.Split('\n').FirstOrDefault(l => l.StartsWith("MemTotal:"));
                if (memTotalLine != null)
                {
                    var parts = memTotalLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var memKB))
                    {
                        return memKB / 1024; // Convert KB to MB
                    }
                }
            }
            
            // Fallback - use GC memory info (approximate)
            var gcInfo = GC.GetGCMemoryInfo();
            return gcInfo.TotalAvailableMemoryBytes / (1024 * 1024);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get total memory");
            return 0;
        }
    }

    private (double UsedPercent, double FreeGB, double TotalGB) GetDiskUsage()
    {
        try
        {
            // Get disk info for root drive
            var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);
            if (drive != null)
            {
                var totalGB = (double)drive.TotalSize / (1024 * 1024 * 1024);
                var freeGB = (double)drive.AvailableFreeSpace / (1024 * 1024 * 1024);
                var usedPercent = ((totalGB - freeGB) / totalGB) * 100;
                
                return (usedPercent, freeGB, totalGB);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get disk usage");
        }
        
        return (0, 0, 0);
    }

    private int GetProcessCount()
    {
        try
        {
            return Process.GetProcesses().Length;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get process count");
            return 0;
        }
    }

    private async Task CheckSystemHealth(SystemStatistics stats)
    {
        var alerts = new List<string>();
        
        // Check CPU
        if (stats.CpuUsagePercent > _cpuThreshold)
        {
            alerts.Add($"🔥 High CPU usage: {stats.CpuUsagePercent:F1}% (threshold: {_cpuThreshold}%)");
        }
        
        // Check Memory
        if (stats.MemoryUsageMB > _memoryThresholdMB)
        {
            alerts.Add($"🧠 High memory usage: {stats.MemoryUsageMB}MB (threshold: {_memoryThresholdMB}MB)");
        }
        
        // Check Disk
        if (stats.DiskUsagePercent > _diskThresholdPercent)
        {
            alerts.Add($"💽 High disk usage: {stats.DiskUsagePercent:F1}% (threshold: {_diskThresholdPercent}%)");
        }
        
        // Check if we should send alerts (respect cooldown)
        if (alerts.Any() && DateTime.UtcNow - _lastNotificationTime > _notificationCooldown)
        {
            var alertMessage = $"🚨 <b>SYSTEM ALERT</b>\n\n" +
                             $"🖥️ <b>Server:</b> {stats.ServerName}\n" +
                             $"🕐 <b>Uptime:</b> {stats.UptimeHours} hours\n\n" +
                             $"<b>Issues Detected:</b>\n" +
                             string.Join("\n", alerts.Select(a => $"• {a}")) + "\n\n" +
                             $"📊 <b>Current Stats:</b>\n" +
                             $"• CPU: {stats.CpuUsagePercent:F1}%\n" +
                             $"• Memory: {stats.MemoryUsageMB}MB / {stats.TotalMemoryMB}MB\n" +
                             $"• Disk: {stats.DiskUsagePercent:F1}% ({stats.DiskFreeGB:F1}GB free)\n" +
                             $"• Processes: {stats.ProcessCount}";

            await _telegramService.SendGlobalNotificationAsync(alertMessage);
            _lastNotificationTime = DateTime.UtcNow;
        }
        
        // Send daily health report at 9 AM (only once per day)
        var today = DateTime.UtcNow.Date;
        if (DateTime.UtcNow.Hour == 9 && 
            DateTime.UtcNow.Minute < _monitoringIntervalMinutes && 
            _lastDailyReportDate.Date != today)
        {
            await SendDailyHealthReport(stats);
            _lastDailyReportDate = today;
        }
    }

    private async Task SendDailyHealthReport(SystemStatistics stats)
    {
        var healthStatus = "🟢 HEALTHY";
        
        if (stats.CpuUsagePercent > _cpuThreshold || 
            stats.MemoryUsageMB > _memoryThresholdMB || 
            stats.DiskUsagePercent > _diskThresholdPercent)
        {
            healthStatus = "🟡 ATTENTION NEEDED";
        }
        
        if (stats.CpuUsagePercent > 95 || stats.DiskUsagePercent > 95)
        {
            healthStatus = "🔴 CRITICAL";
        }

        var memoryPercent = stats.TotalMemoryMB > 0 ? (double)stats.MemoryUsageMB / stats.TotalMemoryMB * 100 : 0;

        var report = $"📋 <b>DAILY SYSTEM HEALTH REPORT</b>\n\n" +
                    $"🖥️ <b>Server:</b> {stats.ServerName}\n" +
                    $"💻 <b>OS:</b> {stats.OperatingSystem}\n" +
                    $"🕐 <b>Uptime:</b> {stats.UptimeHours} hours\n" +
                    $"📈 <b>Status:</b> {healthStatus}\n\n" +
                    $"📊 <b>Performance Metrics:</b>\n" +
                    $"• 🔥 CPU: {stats.CpuUsagePercent:F1}%\n" +
                    $"• 🧠 Memory: {stats.MemoryUsageMB}MB / {stats.TotalMemoryMB}MB ({memoryPercent:F1}%)\n" +
                    $"• 💽 Disk: {stats.DiskUsagePercent:F1}% used ({stats.DiskFreeGB:F1}GB / {stats.DiskTotalGB:F1}GB free)\n" +
                    $"• ⚙️ Processes: {stats.ProcessCount}\n\n" +
                    $"⚡ <b>Thresholds:</b>\n" +
                    $"• CPU Alert: {_cpuThreshold}%\n" +
                    $"• Memory Alert: {_memoryThresholdMB}MB\n" +
                    $"• Disk Alert: {_diskThresholdPercent}%";

        await _telegramService.SendGlobalNotificationAsync(report);
    }
}