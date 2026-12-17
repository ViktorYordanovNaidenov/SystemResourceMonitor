using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SystemResourceMonitor.Models;
using SystemResourceMonitor.Services;

namespace SystemResourceMonitor.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly HardwareMonitorService _monitorService;
        private readonly DatabaseService _dbService;
        private readonly ProcessService _processService;
        private readonly SystemAgentService _agentService;
        private readonly DispatcherTimer _timer;

        private int _logCounter = 0;
        private const int LogIntervalSeconds = 5;
        private string _currentLogFilter = "All";

        // Сензори
        private float _cpuUsage;
        private double _usedRam;
        private double _totalRam;
        private float _ramPercentage;
        private double _usedDisk;
        private double _totalDisk;
        private float _diskPercentage;
        private float _downloadSpeed;
        private float _uploadSpeed;
        private string _statusText = "● Сензорите се опресняват на всяка 1 секунда";

        // Алармена система и прагове
        private double _cpuAlertThreshold = 80.0;
        private double _ramAlertThreshold = 80.0;
        private bool _isAlertActive = false;
        private string _alertMessage = string.Empty;
        private int _alertCooldownSeconds = 0;

        // Агент и режими
        public List<string> AgentModes { get; } = new() { "Офис", "Гейминг", "Еко" };
        private string _selectedAgentMode = "Офис";
        private string _agentRecommendation = "[Агент • Офис] Събиране на първоначални данни...";

        public string SelectedAgentMode
        {
            get => _selectedAgentMode;
            set
            {
                if (_selectedAgentMode != value)
                {
                    _selectedAgentMode = value;
                    OnPropertyChanged();
                    var (cpuLim, ramLim) = _agentService.GetRecommendedThresholds(value);
                    CpuAlertThreshold = cpuLim;
                    RamAlertThreshold = ramLim;
                }
            }
        }

        public string AgentRecommendation
        {
            get => _agentRecommendation;
            set { _agentRecommendation = value; OnPropertyChanged(); }
        }

        // Времева линия (Timeline)
        private const int MaxTimelinePoints = 60;
        private readonly List<double> _cpuHistory = new();
        private readonly List<double> _ramHistory = new();
        private readonly List<double> _selectedProcMemoryHistory = new();

        private PointCollection _cpuTimelinePoints = new();
        private PointCollection _ramTimelinePoints = new();
        private PointCollection _processTimelinePoints = new();
        private string _trackedProcessName = string.Empty;
        private string _trackedProcessInfo = "Изберете процес от падащия списък за проследяване на паметта му във времето.";

        public PointCollection CpuTimelinePoints { get => _cpuTimelinePoints; set { _cpuTimelinePoints = value; OnPropertyChanged(); } }
        public PointCollection RamTimelinePoints { get => _ramTimelinePoints; set { _ramTimelinePoints = value; OnPropertyChanged(); } }
        public PointCollection ProcessTimelinePoints { get => _processTimelinePoints; set { _processTimelinePoints = value; OnPropertyChanged(); } }

        public ObservableCollection<string> ProcessNamesList { get; set; } = new();

        public string TrackedProcessName
        {
            get => _trackedProcessName;
            set
            {
                if (_trackedProcessName != value)
                {
                    _trackedProcessName = value;
                    _selectedProcMemoryHistory.Clear();
                    ProcessTimelinePoints = new PointCollection();
                    OnPropertyChanged();
                }
            }
        }

        public string TrackedProcessInfo { get => _trackedProcessInfo; set { _trackedProcessInfo = value; OnPropertyChanged(); } }

        public double CpuAlertThreshold
        {
            get => _cpuAlertThreshold;
            set { _cpuAlertThreshold = Math.Round(value, 0); OnPropertyChanged(); }
        }

        public double RamAlertThreshold
        {
            get => _ramAlertThreshold;
            set { _ramAlertThreshold = Math.Round(value, 0); OnPropertyChanged(); }
        }

        public bool IsAlertActive
        {
            get => _isAlertActive;
            set { _isAlertActive = value; OnPropertyChanged(); }
        }

        public string AlertMessage
        {
            get => _alertMessage;
            set { _alertMessage = value; OnPropertyChanged(); }
        }

        // Логове
        private List<MetricLogEntry> _allLoadedLogs = new();
        public ObservableCollection<MetricLogEntry> DisplayedLogs { get; set; } = new();

        // Процеси
        private List<ProcessItem> _allProcesses = new();
        public ObservableCollection<ProcessItem> DisplayedProcesses { get; set; } = new();
        private ProcessItem _selectedProcess;
        private string _processSearchQuery = string.Empty;

        public ProcessItem SelectedProcess
        {
            get => _selectedProcess;
            set { _selectedProcess = value; OnPropertyChanged(); }
        }

        public string ProcessSearchQuery
        {
            get => _processSearchQuery;
            set
            {
                _processSearchQuery = value;
                OnPropertyChanged();
                FilterProcesses();
            }
        }

        public float CpuUsage { get => _cpuUsage; set { _cpuUsage = value; OnPropertyChanged(); } }
        public double UsedRam { get => _usedRam; set { _usedRam = value; OnPropertyChanged(); } }
        public double TotalRam { get => _totalRam; set { _totalRam = value; OnPropertyChanged(); } }
        public float RamPercentage { get => _ramPercentage; set { _ramPercentage = value; OnPropertyChanged(); } }
        public double UsedDisk { get => _usedDisk; set { _usedDisk = value; OnPropertyChanged(); } }
        public double TotalDisk { get => _totalDisk; set { _totalDisk = value; OnPropertyChanged(); } }
        public float DiskPercentage { get => _diskPercentage; set { _diskPercentage = value; OnPropertyChanged(); } }
        public float DownloadSpeed { get => _downloadSpeed; set { _downloadSpeed = value; OnPropertyChanged(); } }
        public float UploadSpeed { get => _uploadSpeed; set { _uploadSpeed = value; OnPropertyChanged(); } }
        public string StatusText { get => _statusText; set { _statusText = value; OnPropertyChanged(); } }

        // Команди
        public ICommand RefreshLogsCommand { get; }
        public ICommand FilterAllCommand { get; }
        public ICommand FilterWarningsCommand { get; }
        public ICommand ExportCsvCommand { get; }
        public ICommand RefreshProcessesCommand { get; }
        public ICommand KillProcessCommand { get; }
        public ICommand DismissAlertCommand { get; }

        public MainViewModel()
        {
            _monitorService = new HardwareMonitorService();
            _dbService = new DatabaseService();
            _processService = new ProcessService();
            _agentService = new SystemAgentService();

            RefreshLogsCommand = new RelayCommand(async () => await LoadLogsFromDbAsync());
            FilterAllCommand = new RelayCommand(() => ApplyFilter("All"));
            FilterWarningsCommand = new RelayCommand(() => ApplyFilter("IssuesOnly"));
            ExportCsvCommand = new RelayCommand(ExportToCsv);

            RefreshProcessesCommand = new RelayCommand(async () => await LoadProcessesAsync());
            KillProcessCommand = new RelayCommand(KillSelectedProcess, () => SelectedProcess != null);
            DismissAlertCommand = new RelayCommand(() => IsAlertActive = false);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += async (s, e) => await RefreshAsync();
            _timer.Start();

            _ = RefreshAsync();
            _ = LoadLogsFromDbAsync();
            _ = LoadProcessesAsync();
        }

        private async Task RefreshAsync()
        {
            var metrics = await _monitorService.GetCurrentMetricsAsync();

            CpuUsage = metrics.CpuUsagePercentage;
            UsedRam = metrics.UsedMemoryGb;
            TotalRam = metrics.TotalMemoryGb;
            RamPercentage = metrics.MemoryUsagePercentage;
            UsedDisk = metrics.UsedDiskGb;
            TotalDisk = metrics.TotalDiskGb;
            DiskPercentage = metrics.DiskUsagePercentage;
            DownloadSpeed = metrics.NetworkDownloadKbps;
            UploadSpeed = metrics.NetworkUploadKbps;

            // Обновяване на времевата линия за системата
            UpdateTimeline(metrics.CpuUsagePercentage, metrics.MemoryUsagePercentage);

            // Обновяване на агента
            AgentRecommendation = _agentService.Analyze(metrics, SelectedAgentMode, _allProcesses);

            // Проверка на праговете
            CheckThresholds(metrics);

            // Обновяване на историята за избрания процес на всяка секунда
            if (!string.IsNullOrEmpty(TrackedProcessName))
            {
                var procList = await _processService.GetProcessesAsync();
                double procMem = procList
                    .Where(p => p.ProcessName == TrackedProcessName)
                    .Sum(p => p.MemoryMb);

                UpdateProcessTimeline(procMem);
            }

            // Запис в SQLite на всеки 5 секунди
            _logCounter++;
            if (_logCounter >= LogIntervalSeconds)
            {
                _logCounter = 0;
                await _dbService.InsertLogAsync(metrics, CpuAlertThreshold, RamAlertThreshold);
                StatusText = $"● Последен запис в базата данни: {DateTime.Now:HH:mm:ss}";
            }
        }

        private void UpdateTimeline(double cpu, double ram)
        {
            _cpuHistory.Add(cpu);
            _ramHistory.Add(ram);

            if (_cpuHistory.Count > MaxTimelinePoints) _cpuHistory.RemoveAt(0);
            if (_ramHistory.Count > MaxTimelinePoints) _ramHistory.RemoveAt(0);

            CpuTimelinePoints = BuildPolylinePoints(_cpuHistory, 100.0, 820, 140);
            RamTimelinePoints = BuildPolylinePoints(_ramHistory, 100.0, 820, 140);
        }

        private void UpdateProcessTimeline(double memMb)
        {
            _selectedProcMemoryHistory.Add(memMb);
            if (_selectedProcMemoryHistory.Count > MaxTimelinePoints) _selectedProcMemoryHistory.RemoveAt(0);

            double maxVal = Math.Max(50.0, _selectedProcMemoryHistory.Max() * 1.2);
            ProcessTimelinePoints = BuildPolylinePoints(_selectedProcMemoryHistory, maxVal, 820, 140);
            TrackedProcessInfo = $"{TrackedProcessName}: текущо {memMb:F1} MB (макс. в прозореца: {_selectedProcMemoryHistory.Max():F1} MB)";
        }

        private static PointCollection BuildPolylinePoints(List<double> values, double maxVal, double width, double height)
        {
            var points = new PointCollection();
            if (values.Count == 0) return points;

            double stepX = values.Count > 1 ? width / (MaxTimelinePoints - 1) : width;
            for (int i = 0; i < values.Count; i++)
            {
                double x = i * stepX;
                double clamped = Math.Clamp(values[i], 0, maxVal);
                double y = height - (clamped / maxVal) * height;
                points.Add(new Point(x, y));
            }
            return points;
        }

        private void CheckThresholds(SystemMetrics metrics)
        {
            if (_alertCooldownSeconds > 0)
            {
                _alertCooldownSeconds--;
                return;
            }

            // Строго неравенство (>) според заданието
            bool cpuExceeded = metrics.CpuUsagePercentage > CpuAlertThreshold;
            bool ramExceeded = metrics.MemoryUsagePercentage > RamAlertThreshold;

            if (cpuExceeded || ramExceeded)
            {
                string reasons = string.Empty;
                if (cpuExceeded) reasons += $"CPU натоварване: {metrics.CpuUsagePercentage}% (Лимит: {CpuAlertThreshold}%) ";
                if (ramExceeded) reasons += $"RAM заетост: {metrics.MemoryUsagePercentage}% (Лимит: {RamAlertThreshold}%)";

                AlertMessage = $"ВНИМАНИЕ: Засечено превишаване на праговете!\n{reasons}";
                IsAlertActive = true;
                _alertCooldownSeconds = 10;

                try
                {
                    SystemSounds.Exclamation.Play();
                }
                catch { }
            }
        }

        public async Task LoadLogsFromDbAsync()
        {
            _allLoadedLogs = await _dbService.GetLogsAsync(200);
            ApplyFilter(_currentLogFilter);
        }

        private void ApplyFilter(string mode)
        {
            _currentLogFilter = mode;
            DisplayedLogs.Clear();
            var filtered = mode switch
            {
                "IssuesOnly" => _allLoadedLogs.Where(l => l.StatusMessage == "Warning" || l.StatusMessage == "Critical"),
                _ => _allLoadedLogs
            };

            foreach (var item in filtered)
            {
                DisplayedLogs.Add(item);
            }
        }

        public async Task LoadProcessesAsync()
        {
            _allProcesses = await _processService.GetProcessesAsync();
            FilterProcesses();

            var uniqueNames = _allProcesses
                .Select(p => p.ProcessName)
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            ProcessNamesList.Clear();
            foreach (var name in uniqueNames)
            {
                ProcessNamesList.Add(name);
            }
        }

        private void FilterProcesses()
        {
            DisplayedProcesses.Clear();
            var filtered = string.IsNullOrWhiteSpace(ProcessSearchQuery)
                ? _allProcesses
                : _allProcesses.Where(p => p.ProcessName.Contains(ProcessSearchQuery, StringComparison.OrdinalIgnoreCase));

            foreach (var p in filtered)
            {
                DisplayedProcesses.Add(p);
            }
        }

        private void KillSelectedProcess()
        {
            if (SelectedProcess == null) return;

            var result = MessageBox.Show(
                $"Сигурни ли сте, че искате да прекратите процеса '{SelectedProcess.ProcessName}' (PID: {SelectedProcess.Id})?",
                "Потвърждение",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                if (_processService.KillProcess(SelectedProcess.Id, out string error))
                {
                    MessageBox.Show("Процесът беше прекратен успешно.", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                    _ = LoadProcessesAsync();
                }
                else
                {
                    MessageBox.Show($"Неуспешно прекратяване: {error}", "Грешка при достъп", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportToCsv()
        {
            try
            {
                string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"SystemReport_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
                var sb = new StringBuilder();
                sb.AppendLine("Id,Timestamp,CpuUsage(%),RamUsage(%),UsedRam(GB),DiskUsage(%),Download(KB/s),Upload(KB/s),Status");

                foreach (var log in DisplayedLogs)
                {
                    sb.AppendLine($"{log.Id},{log.Timestamp:yyyy-MM-dd HH:mm:ss},{log.CpuUsage},{log.RamUsagePercent},{log.UsedRamGb},{log.DiskUsagePercent},{log.DownloadSpeedKbps},{log.UploadSpeedKbps},{log.StatusMessage}");
                }

                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
                MessageBox.Show($"Файлът беше успешно експортиран на работния плот:\n{filePath}", "Експорт завършен", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Грешка при експорт: {ex.Message}", "Грешка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void Dispose()
        {
            _timer.Stop();
            _monitorService.Dispose();
        }
    }
}