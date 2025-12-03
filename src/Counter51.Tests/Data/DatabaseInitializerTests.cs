using Counter51.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Tests.Data;

public class DatabaseInitializerTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly DbContextOptions<Counter51DbContext> _options;

    public DatabaseInitializerTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), "Counter51Tests", $"test_{Guid.NewGuid()}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(_testDbPath)!);
        
        _options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseSqlite($"Data Source={_testDbPath}")
            .Options;
    }

    [Fact]
    public async Task InitializeAsync_WithNoDatabase_CreatesNewDatabase()
    {
        // Arrange
        using var context = new Counter51DbContext(_options);
        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        var result = await initializer.InitializeAsync();

        // Assert
        Assert.True(result.Success);
        Assert.True(result.CreatedNew);
        Assert.False(result.Rebuilt);
        Assert.True(File.Exists(_testDbPath));
    }

    [Fact]
    public async Task InitializeAsync_WithExistingValidDatabase_DoesNotRebuild()
    {
        // Arrange - Create valid database first
        using (var context = new Counter51DbContext(_options))
        {
            await context.Database.EnsureCreatedAsync();
            await context.Database.ExecuteSqlRawAsync(
                $"INSERT OR REPLACE INTO settings (Key, Value) VALUES ('schema_version', '{DatabaseInitializer.CurrentSchemaVersion}')");
        }

        // Act
        using (var context = new Counter51DbContext(_options))
        {
            var initializer = new DatabaseInitializer(context, _testDbPath);
            var result = await initializer.InitializeAsync();

            // Assert
            Assert.True(result.Success);
            Assert.False(result.CreatedNew);
            Assert.False(result.Rebuilt);
        }
    }

    [Fact]
    public async Task ValidateSchemaAsync_WithValidSchema_ReturnsNoErrors()
    {
        // Arrange
        using var context = new Counter51DbContext(_options);
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT OR REPLACE INTO settings (Key, Value) VALUES ('schema_version', '{DatabaseInitializer.CurrentSchemaVersion}')");

        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        var result = await initializer.ValidateSchemaAsync();

        // Assert
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ValidateSchemaAsync_WithWrongVersion_ReturnsError()
    {
        // Arrange
        using var context = new Counter51DbContext(_options);
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync(
            "INSERT OR REPLACE INTO settings (Key, Value) VALUES ('schema_version', '0')");

        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        var result = await initializer.ValidateSchemaAsync();

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("version mismatch"));
    }

    [Fact]
    public async Task ValidateSchemaAsync_WithMissingTable_ReturnsError()
    {
        // Arrange - Create partial database
        using var context = new Counter51DbContext(_options);
        var conn = context.Database.GetDbConnection();
        await conn.OpenAsync();
        
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE settings (Key TEXT PRIMARY KEY, Value TEXT);
            INSERT INTO settings VALUES ('schema_version', '1');
        """;
        await cmd.ExecuteNonQueryAsync();

        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        var result = await initializer.ValidateSchemaAsync();

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Missing table"));
    }

    [Fact]
    public async Task ValidateSchemaAsync_WithOldVersion_DetectsMismatch()
    {
        // Arrange - Create database with wrong version
        using var context = new Counter51DbContext(_options);
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync(
            "INSERT OR REPLACE INTO settings (Key, Value) VALUES ('schema_version', '0')");

        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        var validation = await initializer.ValidateSchemaAsync();

        // Assert - Should detect version mismatch
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.Contains("version mismatch"));
        Assert.Equal(0, validation.StoredVersion);
    }

    [Fact]
    public async Task SchemaVersion_IsSetCorrectly_AfterCreation()
    {
        // Arrange
        using var context = new Counter51DbContext(_options);
        var initializer = new DatabaseInitializer(context, _testDbPath);

        // Act
        await initializer.InitializeAsync();
        var validation = await initializer.ValidateSchemaAsync();

        // Assert
        Assert.Equal(DatabaseInitializer.CurrentSchemaVersion, validation.StoredVersion);
    }

    public void Dispose()
    {
        try
        {
            // Clean up test database and any backups
            var dir = Path.GetDirectoryName(_testDbPath);
            if (Directory.Exists(dir))
            {
                foreach (var file in Directory.GetFiles(dir, "*.db"))
                {
                    File.Delete(file);
                }
            }
        }
        catch { }
    }
}

