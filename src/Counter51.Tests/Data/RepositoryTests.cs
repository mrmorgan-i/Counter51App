using Counter51.Core.Models;
using Counter51.Core.Models.Reports;
using Counter51.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Tests.Data;

public class VendorRepositoryTests : IDisposable
{
    private readonly Counter51DbContext _context;
    private readonly VendorRepository _repository;

    public VendorRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        
        _context = new Counter51DbContext(options);
        _repository = new VendorRepository(_context);
    }

    [Fact]
    public async Task AddAsync_AddsVendorToDatabase()
    {
        // Arrange
        var vendor = new Vendor
        {
            Name = "Test Vendor",
            BaseUrl = "https://test.com/sushi",
            CustomerId = "12345"
        };

        // Act
        var result = await _repository.AddAsync(vendor);

        // Assert
        Assert.True(result.Id > 0);
        var saved = await _context.Vendors.FindAsync(result.Id);
        Assert.NotNull(saved);
        Assert.Equal("Test Vendor", saved.Name);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllVendors()
    {
        // Arrange
        await _repository.AddAsync(new Vendor { Name = "Vendor 1", BaseUrl = "http://a.com" });
        await _repository.AddAsync(new Vendor { Name = "Vendor 2", BaseUrl = "http://b.com" });

        // Act
        var result = await _repository.GetAllAsync();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetByNameAsync_ReturnsCorrectVendor()
    {
        // Arrange
        await _repository.AddAsync(new Vendor { Name = "Unique Vendor", BaseUrl = "http://unique.com" });

        // Act
        var result = await _repository.GetByNameAsync("Unique Vendor");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Unique Vendor", result.Name);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesVendor()
    {
        // Arrange
        var vendor = await _repository.AddAsync(new Vendor { Name = "Original", BaseUrl = "http://a.com" });
        vendor.Name = "Updated";

        // Act
        await _repository.UpdateAsync(vendor);

        // Assert
        var saved = await _context.Vendors.FindAsync(vendor.Id);
        Assert.Equal("Updated", saved!.Name);
    }

    [Fact]
    public async Task DeleteAsync_RemovesVendor()
    {
        // Arrange
        var vendor = await _repository.AddAsync(new Vendor { Name = "ToDelete", BaseUrl = "http://delete.com" });
        var id = vendor.Id;

        // Act
        await _repository.DeleteAsync(id);

        // Assert
        var result = await _context.Vendors.FindAsync(id);
        Assert.Null(result);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}

public class TitleReportRepositoryTests : IDisposable
{
    private readonly Counter51DbContext _context;
    private readonly TitleReportRepository _repository;

    public TitleReportRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        
        _context = new Counter51DbContext(options);
        _repository = new TitleReportRepository(_context);
    }

    [Fact]
    public async Task AddRangeAsync_AddsMultipleRecords()
    {
        // Arrange
        var reports = new List<TitleReport>
        {
            CreateTitleReport("Title 1", "Vendor A", 2025, 1, 100),
            CreateTitleReport("Title 2", "Vendor A", 2025, 1, 200),
            CreateTitleReport("Title 3", "Vendor B", 2025, 2, 150)
        };

        // Act
        await _repository.AddRangeAsync(reports);

        // Assert
        var count = await _context.TitleReports.CountAsync();
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task GetAsync_FiltersCorrectly()
    {
        // Arrange
        await _repository.AddRangeAsync(new List<TitleReport>
        {
            CreateTitleReport("Title 1", "Vendor A", 2025, 1, 100),
            CreateTitleReport("Title 2", "Vendor A", 2025, 2, 200),
            CreateTitleReport("Title 3", "Vendor B", 2025, 1, 150)
        });

        // Act
        var result = await _repository.GetAsync(
            vendor: "Vendor A",
            year: 2025,
            startMonth: 1,
            endMonth: 1,
            metricType: null,
            ct: CancellationToken.None);

        // Assert
        Assert.Single(result);
        Assert.Equal("Title 1", result[0].Title);
    }

    [Fact]
    public async Task DeleteByFileAsync_DeletesCorrectRecords()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var context = new Counter51DbContext(options);
        await context.Database.OpenConnectionAsync();
        await context.Database.EnsureCreatedAsync();

        var repo = new TitleReportRepository(context);

        // Arrange
        await repo.AddRangeAsync(new List<TitleReport>
        {
            CreateTitleReport("Title 1", "Vendor A", 2025, 1, 100, "file1.tsv"),
            CreateTitleReport("Title 2", "Vendor A", 2025, 1, 200, "file1.tsv"),
            CreateTitleReport("Title 3", "Vendor A", 2025, 1, 150, "file2.tsv")
        });

        // Act
        await repo.DeleteByFileAsync("file1.tsv");

        // Assert
        var remaining = await context.TitleReports.ToListAsync();
        Assert.Single(remaining);
        Assert.Equal("file2.tsv", remaining[0].FileName);
    }

    [Fact]
    public async Task GetDistinctVendorsAsync_ReturnsUniqueVendors()
    {
        // Arrange
        await _repository.AddRangeAsync(new List<TitleReport>
        {
            CreateTitleReport("Title 1", "Vendor A", 2025, 1, 100),
            CreateTitleReport("Title 2", "Vendor A", 2025, 2, 200),
            CreateTitleReport("Title 3", "Vendor B", 2025, 1, 150)
        });

        // Act
        var result = await _repository.GetDistinctVendorsAsync();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains("Vendor A", result);
        Assert.Contains("Vendor B", result);
    }

    private TitleReport CreateTitleReport(string title, string vendor, int year, int month, int count, string fileName = "test.tsv")
    {
        return new TitleReport
        {
            Title = title,
            Vendor = vendor,
            Platform = "Test Platform",
            MetricType = "Total_Item_Requests",
            Year = year,
            Month = month,
            Count = count,
            FileName = fileName
        };
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}

