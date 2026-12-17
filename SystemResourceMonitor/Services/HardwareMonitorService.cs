using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using SystemResourceMonitor.Models;

namespace SystemResourceMonitor.Services
{
    [SupportedOSPlatform("windows")]
    public class HardwareMonitorService : IDisposable
    {
        private readonly PerformanceCounter _cpuCounter;

        // Полета за изчисляване на мрежовия трафик чрез разлика във времето
        private long _prevBytesReceived = 0;
        private long _prevBytesSent = 0;
        private DateTime _lastNetworkCheckTime = DateTime.UtcNow;

        public HardwareMonitorService()
        {
            _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            _cpuCounter.NextValue();

            InitNetworkBaseline();
        }

        private void InitNetworkBaseline()
        {
            try
            {
                var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(nic => nic.OperationalStatus == OperationalStatus.Up &&
                                  nic.NetworkInterfaceType != NetworkInterfaceType.Loopback);

                _prevBytesReceived = interfaces.Sum(nic => nic.GetIPStatistics().BytesReceived);
                _prevBytesSent = interfaces.Sum(nic => nic.GetIPStatistics().BytesSent);
                _lastNetworkCheckTime = DateTime.UtcNow;
            }
            catch
            {
                _prevBytesReceived = 0;
                _prevBytesSent = 0;
            }
        }

        public async Task<SystemMetrics> GetCurrentMetricsAsync()
        {
            return await Task.Run(() =>
            {
                // 1. CPU
                float cpu = _cpuCounter.NextValue();

                // 2. RAM
                MEMORYSTATUSEX memStatus = new MEMORYSTATUSEX();
                memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));

                double totalRam = 0, freeRam = 0, usedRam = 0;
                float memPercentage = 0;

                if (GlobalMemoryStatusEx(ref memStatus))
                {
                    totalRam = Math.Round((double)memStatus.ullTotalPhys / (1024 * 1024 * 1024), 2);
                    freeRam = Math.Round((double)memStatus.ullAvailPhys / (1024 * 1024 * 1024), 2);
                    usedRam = Math.Round(totalRam - freeRam, 2);
                    memPercentage = memStatus.dwMemoryLoad;
                }

                // 3. Диск C:
                double totalDisk = 0, usedDisk = 0;
                float diskPercentage = 0;
                try
                {
                    var drive = new DriveInfo("C");
                    if (drive.IsReady)
                    {
                        totalDisk = Math.Round((double)drive.TotalSize / (1024 * 1024 * 1024), 1);
                        double freeDisk = Math.Round((double)drive.TotalFreeSpace / (1024 * 1024 * 1024), 1);
                        usedDisk = Math.Round(totalDisk - freeDisk, 1);
                        diskPercentage = (float)Math.Round((usedDisk / totalDisk) * 100, 1);
                    }
                }
                catch { }

                // 4. Мрежа (System.Net.NetworkInformation)
                float downloadKbps = 0;
                float uploadKbps = 0;

                try
                {
                    var now = DateTime.UtcNow;
                    double elapsedSeconds = (now - _lastNetworkCheckTime).TotalSeconds;

                    if (elapsedSeconds > 0)
                    {
                        var activeInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                            .Where(nic => nic.OperationalStatus == OperationalStatus.Up &&
                                          nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                            .ToList();

                        long currentBytesRecv = activeInterfaces.Sum(nic => nic.GetIPStatistics().BytesReceived);
                        long currentBytesSent = activeInterfaces.Sum(nic => nic.GetIPStatistics().BytesSent);

                        if (_prevBytesReceived > 0 && currentBytesRecv >= _prevBytesReceived)
                        {
                            long bytesRecvDelta = currentBytesRecv - _prevBytesReceived;
                            long bytesSentDelta = currentBytesSent - _prevBytesSent;

                            downloadKbps = (float)Math.Round((bytesRecvDelta / 1024.0) / elapsedSeconds, 1);
                            uploadKbps = (float)Math.Round((bytesSentDelta / 1024.0) / elapsedSeconds, 1);
                        }

                        _prevBytesReceived = currentBytesRecv;
                        _prevBytesSent = currentBytesSent;
                        _lastNetworkCheckTime = now;
                    }
                }
                catch { }

                return new SystemMetrics
                {
                    Timestamp = DateTime.Now,
                    CpuUsagePercentage = (float)Math.Round(cpu, 1),
                    TotalMemoryGb = totalRam,
                    UsedMemoryGb = usedRam,
                    FreeMemoryGb = freeRam,
                    MemoryUsagePercentage = memPercentage,
                    TotalDiskGb = totalDisk,
                    UsedDiskGb = usedDisk,
                    DiskUsagePercentage = diskPercentage,
                    NetworkDownloadKbps = downloadKbps,
                    NetworkUploadKbps = uploadKbps
                };
            });
        }

        public void Dispose()
        {
            _cpuCounter?.Dispose();
        }

        #region Windows API Native Methods
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
        #endregion
    }
}