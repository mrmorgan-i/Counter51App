using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// Database initialization with schema validation
/// </summary>
public class DatabaseInitializer
{
    public const int CurrentSchemaVersion = 1;
    
    private readonly Counter51DbContext _context;
    private readonly string _dbPath;

    public DatabaseInitializer(Counter51DbContext context, string dbPath)
    {
        _context = context;
        _dbPath = dbPath;
    }

    public async Task<InitializationResult> InitializeAsync()
    {
        var result = new InitializationResult();

        try
        {
            var dbFileExists = File.Exists(_dbPath);
            
            Log.Information("Ensuring database schema exists at {Path}", _dbPath);
            await _context.Database.EnsureCreatedAsync();
            
            if (!dbFileExists)
            {
                Log.Information("Created new database at {Path}", _dbPath);
                await SetSchemaVersionAsync(CurrentSchemaVersion);
                result.CreatedNew = true;
                result.Success = true;
                return result;
            }

            // Database file existed, validate schema version
            var validation = await ValidateSchemaAsync();
            result.ValidationResult = validation;

            if (validation.IsValid)
            {
                Log.Information("Database schema is valid (version {Version})", validation.StoredVersion);
                result.Success = true;
                return result;
            }

            // Schema mismatch detected
            Log.Warning("Database schema mismatch detected: {Errors}", 
                string.Join(", ", validation.Errors));

            // Try to backup old database
            try
            {
                var backupPath = await BackupDatabaseAsync();
                result.BackupPath = backupPath;
                Log.Information("Backed up old database to {Path}", backupPath);
            }
            catch (Exception backupEx)
            {
                Log.Warning(backupEx, "Could not backup database, continuing with rebuild");
            }

            // Try to delete and recreate - if file is locked, try dropping tables instead
            try
            {
                await _context.Database.CloseConnectionAsync();
                
                await Task.Delay(500);
                
                await _context.Database.EnsureDeletedAsync();
                await _context.Database.EnsureCreatedAsync();
            }
            catch (IOException ioEx)
            {
                Log.Warning(ioEx, "Could not delete database file, attempting to drop and recreate tables");
                
                // File is locked
                await DropAllTablesAndRecreateAsync();
            }
            
            await SetSchemaVersionAsync(CurrentSchemaVersion);
            
            result.Rebuilt = true;
            result.Success = true;
            Log.Information("Database rebuilt successfully with schema version {Version}", CurrentSchemaVersion);

            return result;
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            Log.Error(ex, "Database initialization failed");
            return result;
        }
    }

    // Validate that database schema matches expected structure
    public async Task<SchemaValidationResult> ValidateSchemaAsync()
    {
        var result = new SchemaValidationResult();

        try
        {
            // Check schema version
            result.StoredVersion = await GetSchemaVersionAsync();
            
            if (result.StoredVersion != CurrentSchemaVersion)
            {
                result.Errors.Add($"Schema version mismatch: expected {CurrentSchemaVersion}, found {result.StoredVersion}");
            }

            // Validate required tables exist
            var requiredTables = new[] 
            { 
                // Core tables
                "vendors", "pr_reports", "dr_reports", "tr_reports", "ir_reports", 
                "costs", "settings",
                // Standard view tables
                "pr_p1_reports",
                "dr_d1_reports", "dr_d2_reports",
                "tr_b1_reports", "tr_b2_reports", "tr_b3_reports",
                "tr_j1_reports", "tr_j2_reports", "tr_j3_reports", "tr_j4_reports",
                "ir_a1_reports", "ir_m1_reports"
            };

            var existingTables = await GetExistingTablesAsync();

            foreach (var table in requiredTables)
            {
                if (!existingTables.Contains(table, StringComparer.OrdinalIgnoreCase))
                {
                    result.Errors.Add($"Missing table: {table}");
                }
            }

            // Validate key columns exist in each table
            var tableColumns = new Dictionary<string, string[]>
            {
                ["vendors"] = new[] { "Id", "Name", "BaseUrl", "CustomerId" },
                ["pr_reports"] = new[] { "Id", "Vendor", "Platform", "MetricType", "Year", "Month", "Count" },
                ["dr_reports"] = new[] { "Id", "Vendor", "database_name", "Platform", "MetricType", "Year", "Month", "Count" },
                ["tr_reports"] = new[] { "Id", "Vendor", "Title", "Platform", "MetricType", "Year", "Month", "Count" },
                ["ir_reports"] = new[] { "Id", "Vendor", "Item", "Platform", "MetricType", "Year", "Month", "Count" },
                ["costs"] = new[] { "Id", "ReportType", "Vendor", "Name", "Year" },
                ["settings"] = new[] { "Key", "Value" }
            };

            foreach (var (table, requiredColumns) in tableColumns)
            {
                if (!existingTables.Contains(table, StringComparer.OrdinalIgnoreCase))
                    continue;

                var existingColumns = await GetTableColumnsAsync(table);
                
                foreach (var column in requiredColumns)
                {
                    if (!existingColumns.Contains(column, StringComparer.OrdinalIgnoreCase))
                    {
                        result.Errors.Add($"Missing column: {table}.{column}");
                    }
                }
            }

            result.IsValid = result.Errors.Count == 0;
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Validation error: {ex.Message}");
            Log.Error(ex, "Schema validation failed");
        }

        return result;
    }

    private async Task<int> GetSchemaVersionAsync()
    {
        try
        {
            var conn = _context.Database.GetDbConnection();
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Value FROM settings WHERE Key = 'schema_version'";
            
            var result = await cmd.ExecuteScalarAsync();
            if (result != null && int.TryParse(result.ToString(), out var version))
                return version;
        }
        catch
        {
            // Table might not exist or no version set
        }

        return 0;
    }

    private async Task SetSchemaVersionAsync(int version)
    {
        try
        {
            // Use raw SQL to avoid EF tracking issues
            await _context.Database.ExecuteSqlRawAsync(
                "INSERT OR REPLACE INTO settings (Key, Value) VALUES ('schema_version', {0})",
                version.ToString());
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to set schema version");
        }
    }

    private async Task<HashSet<string>> GetExistingTablesAsync()
    {
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var conn = _context.Database.GetDbConnection();
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
            
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get existing tables");
        }

        return tables;
    }

    private async Task<HashSet<string>> GetTableColumnsAsync(string tableName)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var conn = _context.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info({tableName})";
            
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(1));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get columns for table {Table}", tableName);
        }

        return columns;
    }

    private async Task DropAllTablesAndRecreateAsync()
    {
        try
        {
            var conn = _context.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            // Get all table names
            var tables = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    tables.Add(reader.GetString(0));
                }
            }

            // Drop each table
            foreach (var table in tables)
            {
                using var dropCmd = conn.CreateCommand();
                dropCmd.CommandText = $"DROP TABLE IF EXISTS [{table}]";
                await dropCmd.ExecuteNonQueryAsync();
                Log.Debug("Dropped table {Table}", table);
            }

            // Close and reopen to clear any cached schema
            await conn.CloseAsync();
            
            // Recreate schema
            await _context.Database.EnsureCreatedAsync();
            
            Log.Information("Successfully dropped and recreated all tables");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to drop and recreate tables");
            throw;
        }
    }

    private async Task<string> BackupDatabaseAsync()
    {
        var backupDir = Path.GetDirectoryName(_dbPath)!;
        var backupName = $"counter51_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var backupPath = Path.Combine(backupDir, backupName);

        // Close connection before copying
        await _context.Database.CloseConnectionAsync();

        File.Copy(_dbPath, backupPath, overwrite: true);

        return backupPath;
    }
}

// Result of database initialization
public class InitializationResult
{
    public bool Success { get; set; }
    public bool CreatedNew { get; set; }
    public bool Rebuilt { get; set; }
    public string? BackupPath { get; set; }
    public string? Error { get; set; }
    public SchemaValidationResult? ValidationResult { get; set; }
}

// Result of schema validation
public class SchemaValidationResult
{
    public bool IsValid { get; set; }
    public int StoredVersion { get; set; }
    public List<string> Errors { get; set; } = new();
}

