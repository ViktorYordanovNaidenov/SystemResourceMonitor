using System;
using System.Collections.Generic;
using System.Linq;
using SystemResourceMonitor.Models;

namespace SystemResourceMonitor.Services
{
    public class SystemAgentService
    {
        private readonly Queue<float> _cpuWindow = new();
        private readonly Queue<float> _ramWindow = new();
        private const int WindowSize = 10;

        public (double cpuThreshold, double ramThreshold) GetRecommendedThresholds(string mode)
        {
            return mode switch
            {
                "Гейминг" => (95, 92),
                "Еко" => (45, 70),
                _ => (80, 80) // Офис / Нормален режим
            };
        }

        public string Analyze(SystemMetrics metrics, string mode, List<ProcessItem> topProcesses)
        {
            _cpuWindow.Enqueue(metrics.CpuUsagePercentage);
            _ramWindow.Enqueue(metrics.MemoryUsagePercentage);

            if (_cpuWindow.Count > WindowSize) _cpuWindow.Dequeue();
            if (_ramWindow.Count > WindowSize) _ramWindow.Dequeue();

            float avgCpu = _cpuWindow.Average();
            float avgRam = _ramWindow.Average();
            var topRamProc = topProcesses?.OrderByDescending(p => p.MemoryMb).FirstOrDefault();

            var (cpuLimit, ramLimit) = GetRecommendedThresholds(mode);

            // Проверка за стабилен тренд на покачване
            bool ramRising = false;
            if (_ramWindow.Count >= 5)
            {
                var arr = _ramWindow.ToArray();
                ramRising = arr[^1] > arr[0] + 2.0f;
            }

            if (metrics.CpuUsagePercentage > cpuLimit)
            {
                return $"[Агент • {mode}] Критично CPU натоварване ({metrics.CpuUsagePercentage:F1}% > {cpuLimit}%). Средно за последните {_cpuWindow.Count}s: {avgCpu:F1}%. Проверете процесите в таб 'Процеси'.";
            }

            if (metrics.MemoryUsagePercentage > ramLimit)
            {
                string procInfo = topRamProc != null ? $" Най-тежък процес: {topRamProc.ProcessName} ({topRamProc.MemoryMb:F0} MB)." : "";
                return $"[Агент • {mode}] Висока заетост на RAM ({metrics.MemoryUsagePercentage:F0}% > {ramLimit}%).{procInfo}";
            }

            if (ramRising)
            {
                string procInfo = topRamProc != null ? $" Следете {topRamProc.ProcessName} ({topRamProc.MemoryMb:F0} MB)." : "";
                return $"[Агент • {mode}] Засечен е постоянен ръст на RAM (+{_ramWindow.Last() - _ramWindow.First():F1}% за прозореца).{procInfo}";
            }

            if (mode == "Гейминг" && metrics.NetworkDownloadKbps > 2048)
            {
                return $"[Агент • Гейминг] Висок входящ трафик ({metrics.NetworkDownloadKbps:F0} KB/s). Възможен е лаг от фонови изтегляния.";
            }

            if (mode == "Еко" && avgCpu > 35)
            {
                return $"[Агент • Еко] Средното CPU натоварване ({avgCpu:F1}%) е високо за енергоспестяващ режим.";
            }

            return $"[Агент • {mode}] Системата работи оптимално. Средно CPU: {avgCpu:F1}%, RAM: {avgRam:F1}%.";
        }
    }
}