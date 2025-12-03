using Counter51.Core.Models.Reports;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Tests.Services;

public class ReportQueryServiceTests : IDisposable
{
    private readonly Counter51DbContext _context;
    private readonly ReportQueryService _queryService;

    public ReportQueryServiceTests()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        
        _context = new Counter51DbContext(options);
        _queryService = new ReportQueryService(_context);
    }

    [Fact]
    public async Task GetMonthlyTotalsAsync_ReturnsTotalsByMonth()
    {
        // Arrange
        await SeedTitleReports();

        // Act
        var result = await _queryService.GetMonthlyTotalsAsync("TR", null, 2025);

        // Assert
        Assert.True(result.Count > 0);
        Assert.Contains(1, result.Keys);
        Assert.Equal(150, result[1]);
    }

    [Fact]
    public async Task GetMonthlyTotalsAsync_FiltersByVendor()
    {
        // Arrange
        await SeedTitleReports();

        // Act
        var result = await _queryService.GetMonthlyTotalsAsync("TR", "Vendor A", 2025);

        // Assert
        Assert.Single(result);
        Assert.Equal(100, result[1]);
    }

    [Fact]
    public async Task GetTopItemsAsync_ReturnsTopItems()
    {
        // Arrange
        await SeedTitleReports();

        // Act
        var result = await _queryService.GetTopItemsAsync("TR", null, 2025, 10);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("Title 1", result[0].Name);
        Assert.Equal(100, result[0].TotalUsage);
    }

    [Fact]
    public async Task GetMetricTypesAsync_ReturnsUniqueTypes()
    {
        // Arrange
        await SeedTitleReports();

        // Act
        var result = await _queryService.GetMetricTypesAsync("TR");

        // Assert
        Assert.Contains("Total_Item_Requests", result);
    }

    [Fact]
    public async Task GetDataTypesAsync_ReturnsUniqueTypes()
    {
        // Arrange
        await SeedTitleReports();

        // Act
        var result = await _queryService.GetDataTypesAsync("TR");

        // Assert
        Assert.Contains("Journal", result);
    }

    [Fact]
    public async Task GetMonthlyTotalsAsync_WorksForDatabaseReports()
    {
        // Arrange
        await SeedDatabaseReports();

        // Act
        var result = await _queryService.GetMonthlyTotalsAsync("DR", null, 2025);

        // Assert
        Assert.True(result.Count > 0);
        Assert.Equal(200, result[1]); // Total for January
    }

    [Fact]
    public async Task GetMonthlyTotalsAsync_WorksForPlatformReports()
    {
        // Arrange
        await SeedPlatformReports();

        // Act
        var result = await _queryService.GetMonthlyTotalsAsync("PR", null, 2025);

        // Assert
        Assert.True(result.Count > 0);
        Assert.Equal(300, result[1]);
    }

    [Fact]
    public async Task GetTopItemsAsync_RespectsLimit()
    {
        // Arrange
        for (int i = 0; i < 20; i++)
        {
            _context.TitleReports.Add(new TitleReport
            {
                Title = $"Title {i}",
                Vendor = "Vendor",
                Platform = "Platform",
                MetricType = "Total_Item_Requests",
                Year = 2025,
                Month = 1,
                Count = 100 - i,
                FileName = "test.tsv"
            });
        }
        await _context.SaveChangesAsync();

        // Act
        var result = await _queryService.GetTopItemsAsync("TR", null, 2025, 5);

        // Assert
        Assert.Equal(5, result.Count);
    }

    private async Task SeedTitleReports()
    {
        _context.TitleReports.AddRange(
            new TitleReport
            {
                Title = "Title 1",
                Vendor = "Vendor A",
                Platform = "Platform A",
                MetricType = "Total_Item_Requests",
                DataType = "Journal",
                Year = 2025,
                Month = 1,
                Count = 100,
                FileName = "test1.tsv"
            },
            new TitleReport
            {
                Title = "Title 2",
                Vendor = "Vendor B",
                Platform = "Platform B",
                MetricType = "Total_Item_Requests",
                DataType = "Journal",
                Year = 2025,
                Month = 1,
                Count = 50,
                FileName = "test2.tsv"
            }
        );
        await _context.SaveChangesAsync();
    }

    private async Task SeedDatabaseReports()
    {
        _context.DatabaseReports.Add(new DatabaseReport
        {
            DatabaseName = "DB 1",
            Vendor = "Vendor A",
            Platform = "Platform A",
            MetricType = "Searches_Regular",
            DataType = "Database",
            Year = 2025,
            Month = 1,
            Count = 200,
            FileName = "dr_test.tsv"
        });
        await _context.SaveChangesAsync();
    }

    private async Task SeedPlatformReports()
    {
        _context.PlatformReports.Add(new PlatformReport
        {
            Platform = "Platform A",
            Vendor = "Vendor A",
            MetricType = "Searches_Platform",
            DataType = "Journal",
            Year = 2025,
            Month = 1,
            Count = 300,
            FileName = "pr_test.tsv"
        });
        await _context.SaveChangesAsync();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}

