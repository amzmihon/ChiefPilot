using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChiefPilot.Services;

/// <summary>
/// Service for monitoring system resources (CPU, RAM, GPU, Temperature, Power)
/// </summary>
public class SystemMonitorService : IDisposable
{
    private readonly PerformanceCounter? _cpuCounter;
    private readonly PerformanceCounter? _ramCounter;
    private readonly System.Timers.Timer _updateTimer;
    private bool _disposed;

    public event EventHandler<SystemStats>? StatsUpdated;

    public SystemStats CurrentStats { get; private set; } = new();

    public SystemMonitorService()
    {
        try
        {
            _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            _ramCounter = new PerformanceCounter("Memory", "Available MBytes");
            
            // Initial read to initialize counters
            _cpuCounter.NextValue();
        }
        catch
        {
            // Performance counters may not be available
        }

        _updateTimer = new System.Timers.Timer(1000); // Update every second
        _updateTimer.Elapsed += (s, e) => UpdateStats();
        _updateTimer.AutoReset = true;
    }

    public void StartMonitoring()
    {
        _updateTimer.Start();
    }

    public void StopMonitoring()
    {
        _updateTimer.Stop();
    }

    private void UpdateStats()
    {
        try
        {
            var stats = new SystemStats
            {
                CpuUsage = GetCpuUsage(),
                RamUsed = GetRamUsed(),
                RamTotal = GetTotalRam(),
                RamAvailable = GetAvailableRam(),
                GpuUsage = 0, // Requires AMD ADL SDK
                CpuTemperature = 0, // Requires admin + WMI
                GpuTemperature = 0,
                PowerConsumption = 0,
                BatteryStatus = GetBatteryStatus(),
                Timestamp = DateTime.Now
            };

            CurrentStats = stats;
            StatsUpdated?.Invoke(this, stats);
        }
        catch { }
    }

    private double GetCpuUsage()
    {
        try
        {
            return _cpuCounter?.NextValue() ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private double GetRamUsed()
    {
        try
        {
            var total = GetTotalRam();
            var available = GetAvailableRam();
            return total - available;
        }
        catch
        {
            return 0;
        }
    }

    private double GetTotalRam()
    {
        try
        {
            var gcMemoryInfo = GC.GetGCMemoryInfo();
            return gcMemoryInfo.TotalAvailableMemoryBytes / (1024.0 * 1024.0 * 1024.0); // Convert to GB
        }
        catch
        {
            return 64; // Default assumption
        }
    }

    private double GetAvailableRam()
    {
        try
        {
            return (_ramCounter?.NextValue() ?? 0) / 1024.0; // Convert MB to GB
        }
        catch
        {
            return 0;
        }
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    private BatteryInfo GetBatteryStatus()
    {
        try
        {
            if (GetSystemPowerStatus(out var status))
            {
                bool hasBattery = status.BatteryFlag != 128; // 128 = No system battery
                return new BatteryInfo
                {
                    HasBattery = hasBattery,
                    ChargePercent = hasBattery ? status.BatteryLifePercent : 0,
                    IsCharging = status.ACLineStatus == 1,
                    RemainingTime = status.BatteryLifeTime > 0 
                        ? TimeSpan.FromSeconds(status.BatteryLifeTime) 
                        : TimeSpan.Zero
                };
            }
        }
        catch { }
        
        return new BatteryInfo { HasBattery = false };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _updateTimer.Stop();
        _updateTimer.Dispose();
        _cpuCounter?.Dispose();
        _ramCounter?.Dispose();
    }
}

/// <summary>
/// System statistics snapshot
/// </summary>
public class SystemStats
{
    public double CpuUsage { get; set; }
    public double RamUsed { get; set; }
    public double RamTotal { get; set; }
    public double RamAvailable { get; set; }
    public double GpuUsage { get; set; }
    public double CpuTemperature { get; set; }
    public double GpuTemperature { get; set; }
    public double PowerConsumption { get; set; }
    public BatteryInfo BatteryStatus { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// Battery information
/// </summary>
public class BatteryInfo
{
    public bool HasBattery { get; set; }
    public int ChargePercent { get; set; }
    public bool IsCharging { get; set; }
    public TimeSpan RemainingTime { get; set; }
}
