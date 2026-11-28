using System;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices.ComTypes;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.System.Power;

namespace CraftNotch.Services;

public class SystemMonitorService
{
    private readonly DispatcherTimer _timer;
    private ulong _prevIdleTime;
    private ulong _prevKernelTime;
    private ulong _prevUserTime;

    private bool _prevCapsLock;
    private bool _prevNumLock;
    private int _pingCounter;

    private long _prevRxBytes;
    private long _prevTxBytes;
    private DateTime _prevNetSample = DateTime.MinValue;
    private PerformanceCounterCategory? _gpuCategory;

    public int CpuPercentage { get; private set; }
    public int GpuPercentage { get; private set; }
    public int RamPercentage { get; private set; }
    public int BatteryPercentage { get; private set; } = 100;
    public bool IsCharging { get; private set; }
    public bool HasBattery { get; private set; }
    public int PingMs { get; private set; } = 24;
    public string PingStatus { get; private set; } = "Good";
    public string NetDownLabel { get; private set; } = "0 B/s";
    public string NetUpLabel { get; private set; } = "0 B/s";

    public event Action<int, int, int>? PerformanceUpdated;
    public event Action<string, string>? NetworkUpdated;
    public event Action<int, bool>? BatteryUpdated;
    public event Action<string, bool>? LockKeyToggled;
    public event Action<int, string>? PingUpdated;

    public SystemMonitorService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => PollSystem();
        InitCpuTimes();
        SampleNetworkBytes();
        try { _gpuCategory = new PerformanceCounterCategory("GPU Engine"); } catch { }
    }

    public void Start()
    {
        PollSystem();
        _timer.Start();
    }
    public void Stop() => _timer.Stop();

    private void InitCpuTimes()
    {
        if (Win32Helper.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            _prevIdleTime = ToUInt64(idle);
            _prevKernelTime = ToUInt64(kernel);
            _prevUserTime = ToUInt64(user);
        }
        _prevCapsLock = (Win32Helper.GetKeyState(Win32Helper.VK_CAPITAL) & 1) != 0;
        _prevNumLock = (Win32Helper.GetKeyState(Win32Helper.VK_NUMLOCK) & 1) != 0;
    }

    private void PollSystem()
    {
        if (Win32Helper.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong idleTime = ToUInt64(idle);
            ulong kernelTime = ToUInt64(kernel);
            ulong userTime = ToUInt64(user);

            ulong usr = userTime - _prevUserTime;
            ulong ker = kernelTime - _prevKernelTime;
            ulong idl = idleTime - _prevIdleTime;

            ulong sys = ker + usr;
            if (sys > 0)
            {
                CpuPercentage = (int)Math.Clamp((sys - idl) * 100 / sys, 0, 100);
            }

            _prevIdleTime = idleTime;
            _prevKernelTime = kernelTime;
            _prevUserTime = userTime;
        }

        var memStatus = new Win32Helper.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32Helper.MEMORYSTATUSEX>() };
        if (Win32Helper.GlobalMemoryStatusEx(ref memStatus))
        {
            RamPercentage = (int)memStatus.dwMemoryLoad;
        }

        // Light periodic GPU sample every 2s
        if (_pingCounter % 2 == 0)
        {
            _ = Task.Run(SampleGpuAsync);
        }

        PerformanceUpdated?.Invoke(CpuPercentage, GpuPercentage, RamPercentage);

        SampleNetworkRates();

        try
        {
            var batteryStatus = PowerManager.BatteryStatus;
            HasBattery = batteryStatus != BatteryStatus.NotPresent;
            if (HasBattery)
            {
                BatteryPercentage = PowerManager.RemainingChargePercent;
                IsCharging = PowerManager.PowerSupplyStatus != PowerSupplyStatus.NotPresent &&
                             (batteryStatus == BatteryStatus.Charging || PowerManager.PowerSupplyStatus == PowerSupplyStatus.Adequate);
                BatteryUpdated?.Invoke(BatteryPercentage, IsCharging);
            }
        }
        catch { }

        bool caps = (Win32Helper.GetKeyState(Win32Helper.VK_CAPITAL) & 1) != 0;
        if (caps != _prevCapsLock)
        {
            _prevCapsLock = caps;
            LockKeyToggled?.Invoke("Caps Lock", caps);
        }

        bool num = (Win32Helper.GetKeyState(Win32Helper.VK_NUMLOCK) & 1) != 0;
        if (num != _prevNumLock)
        {
            _prevNumLock = num;
            LockKeyToggled?.Invoke("Num Lock", num);
        }

        if (++_pingCounter % 5 == 0)
        {
            _ = CheckPingAsync();
        }
    }

    private void SampleGpuAsync()
    {
        if (_gpuCategory == null) return;
        try
        {
            var instances = _gpuCategory.GetInstanceNames()
                .Where(n => n.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                .Take(4)
                .ToArray();
            double total = 0;
            foreach (var name in instances)
            {
                using var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", name);
                total += counter.NextValue();
            }
            GpuPercentage = (int)Math.Clamp(Math.Round(total), 0, 100);
        }
        catch
        {
            _gpuCategory = null;
        }
    }

    private (long rx, long tx) SampleNetworkBytes()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                var stats = nic.GetIPStatistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
        }
        catch { }
        return (rx, tx);
    }

    private void SampleNetworkRates()
    {
        var (rx, tx) = SampleNetworkBytes();
        var now = DateTime.UtcNow;
        if (_prevNetSample != DateTime.MinValue)
        {
            double secs = Math.Max(0.25, (now - _prevNetSample).TotalSeconds);
            double downRate = Math.Max(0, (rx - _prevRxBytes) / secs);
            double upRate = Math.Max(0, (tx - _prevTxBytes) / secs);
            NetDownLabel = FormatRate(downRate);
            NetUpLabel = FormatRate(upRate);
            NetworkUpdated?.Invoke(NetDownLabel, NetUpLabel);
        }
        _prevRxBytes = rx;
        _prevTxBytes = tx;
        _prevNetSample = now;
    }

    private static string FormatRate(double bytesPerSec)
    {
        if (bytesPerSec < 1024) return $"{(int)Math.Round(bytesPerSec)} B/s";
        if (bytesPerSec < 1024 * 1024) return $"{bytesPerSec / 1024.0:F0} KB/s";
        return $"{bytesPerSec / (1024.0 * 1024.0):F1} MB/s";
    }

    private async Task CheckPingAsync()
    {
        try
        {
            using var pinger = new Ping();
            var reply = await pinger.SendPingAsync("1.1.1.1", 1200);
            if (reply.Status == IPStatus.Success)
            {
                PingMs = (int)reply.RoundtripTime;
                PingStatus = PingMs < 60 ? "Good" : (PingMs < 140 ? "Fair" : "Poor");
            }
            else
            {
                PingStatus = "Offline";
            }
        }
        catch
        {
            PingStatus = "Offline";
        }

        PingUpdated?.Invoke(PingMs, PingStatus);
    }

    private static ulong ToUInt64(FILETIME ft)
        => ((ulong)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
}
