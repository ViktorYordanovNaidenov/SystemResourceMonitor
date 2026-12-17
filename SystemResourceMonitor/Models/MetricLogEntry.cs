using System;

namespace SystemResourceMonitor.Models
{
    public class MetricLogEntry
    {
        public int Id { get; set; }
        public DateTime Timestamp { get; set; }
        public float CpuUsage { get; set; }
        public float RamUsagePercent { get; set; }
        public double UsedRamGb { get; set; }
        public float DiskUsagePercent { get; set; }
        public float DownloadSpeedKbps { get; set; }
        public float UploadSpeedKbps { get; set; }
        public string StatusMessage { get; set; } // "Normal", "Warning", "Critical"
    }
}