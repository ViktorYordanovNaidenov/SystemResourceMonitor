namespace SystemResourceMonitor.Models
{
    public class ProcessItem
    {
        public int Id { get; set; }
        public string ProcessName { get; set; }
        public double MemoryMb { get; set; }
        public int ThreadCount { get; set; }
    }
}