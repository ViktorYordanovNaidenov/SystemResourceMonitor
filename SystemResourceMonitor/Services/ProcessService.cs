using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using SystemResourceMonitor.Models;

namespace SystemResourceMonitor.Services
{
    public class ProcessService
    {
        public async Task<List<ProcessItem>> GetProcessesAsync()
        {
            return await Task.Run(() =>
            {
                var list = new List<ProcessItem>();
                var processes = Process.GetProcesses();

                foreach (var p in processes)
                {
                    try
                    {
                        list.Add(new ProcessItem
                        {
                            Id = p.Id,
                            ProcessName = p.ProcessName,
                            MemoryMb = Math.Round((double)p.WorkingSet64 / (1024 * 1024), 1),
                            ThreadCount = p.Threads.Count
                        });
                    }
                    catch
                    {
                        // Някои системни процеси отказват достъп до дескрипторите си
                    }
                }

                return list.OrderByDescending(p => p.MemoryMb).ToList();
            });
        }

        public bool KillProcess(int processId, out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                var process = Process.GetProcessById(processId);
                process.Kill();
                process.WaitForExit(1000);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}