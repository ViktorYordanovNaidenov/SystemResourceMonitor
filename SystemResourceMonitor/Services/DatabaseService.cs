using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using SystemResourceMonitor.Models;

namespace SystemResourceMonitor.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService()
        {
            string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "system_monitor.db");
            _connectionString = $"Data Source={dbPath}";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            string createTableSql = @"
                CREATE TABLE IF NOT EXISTS MetricsLog (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp TEXT NOT NULL,
                    CpuUsage REAL NOT NULL,
                    RamUsagePercent REAL NOT NULL,
                    UsedRamGb REAL NOT NULL,
                    DiskUsagePercent REAL NOT NULL,
                    DownloadKbps REAL NOT NULL,
                    UploadKbps REAL NOT NULL,
                    StatusMessage TEXT NOT NULL
                );";

            using var command = new SqliteCommand(createTableSql, connection);
            command.ExecuteNonQuery();
        }

        public async Task InsertLogAsync(SystemMetrics metrics, double cpuThreshold, double ramThreshold)
        {
            // Строго неравенство (>), за да отговаря на заданието (при праг 80% стойност 80% е норма, 91% е превишение)
            string status = "Normal";
            if (metrics.CpuUsagePercentage > cpuThreshold || metrics.MemoryUsagePercentage > ramThreshold)
            {
                status = "Critical";
            }
            else if (metrics.CpuUsagePercentage > Math.Max(0, cpuThreshold - 15) ||
                     metrics.MemoryUsagePercentage > Math.Max(0, ramThreshold - 15))
            {
                status = "Warning";
            }

            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            string insertSql = @"
                INSERT INTO MetricsLog (Timestamp, CpuUsage, RamUsagePercent, UsedRamGb, DiskUsagePercent, DownloadKbps, UploadKbps, StatusMessage)
                VALUES (@Timestamp, @CpuUsage, @RamUsagePercent, @UsedRamGb, @DiskUsagePercent, @DownloadKbps, @UploadKbps, @StatusMessage);";

            using var command = new SqliteCommand(insertSql, connection);
            command.Parameters.AddWithValue("@Timestamp", metrics.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
            command.Parameters.AddWithValue("@CpuUsage", metrics.CpuUsagePercentage);
            command.Parameters.AddWithValue("@RamUsagePercent", metrics.MemoryUsagePercentage);
            command.Parameters.AddWithValue("@UsedRamGb", metrics.UsedMemoryGb);
            command.Parameters.AddWithValue("@DiskUsagePercent", metrics.DiskUsagePercentage);
            command.Parameters.AddWithValue("@DownloadKbps", metrics.NetworkDownloadKbps);
            command.Parameters.AddWithValue("@UploadKbps", metrics.NetworkUploadKbps);
            command.Parameters.AddWithValue("@StatusMessage", status);

            await command.ExecuteNonQueryAsync();
        }

        public async Task<List<MetricLogEntry>> GetLogsAsync(int limit = 200)
        {
            var logs = new List<MetricLogEntry>();

            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            string query = $"SELECT Id, Timestamp, CpuUsage, RamUsagePercent, UsedRamGb, DiskUsagePercent, DownloadKbps, UploadKbps, StatusMessage FROM MetricsLog ORDER BY Id DESC LIMIT {limit};";

            using var command = new SqliteCommand(query, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                logs.Add(new MetricLogEntry
                {
                    Id = reader.GetInt32(0),
                    Timestamp = DateTime.Parse(reader.GetString(1)),
                    CpuUsage = reader.GetFloat(2),
                    RamUsagePercent = reader.GetFloat(3),
                    UsedRamGb = reader.GetDouble(4),
                    DiskUsagePercent = reader.GetFloat(5),
                    DownloadSpeedKbps = reader.GetFloat(6),
                    UploadSpeedKbps = reader.GetFloat(7),
                    StatusMessage = reader.GetString(8)
                });
            }

            return logs;
        }
    }
}