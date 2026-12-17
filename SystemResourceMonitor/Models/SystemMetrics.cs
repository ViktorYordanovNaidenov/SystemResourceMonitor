using System;

namespace SystemResourceMonitor.Models
{
    public class SystemMetrics
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;

        // CPU
        public float CpuUsagePercentage { get; set; }

        // RAM
        public double TotalMemoryGb { get; set; }
        public double UsedMemoryGb { get; set; }
        public double FreeMemoryGb { get; set; }
        public float MemoryUsagePercentage { get; set; }

        // Диск (C:)
        public double TotalDiskGb { get; set; }
        public double UsedDiskGb { get; set; }
        public float DiskUsagePercentage { get; set; }

        // Мрежа (KB/s)
        public float NetworkDownloadKbps { get; set; }
        public float NetworkUploadKbps { get; set; }
    }
}