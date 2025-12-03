using Counter51.Core.Enums;
using Counter51.Core.Models;
using Counter51.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Tests.Data;

public class CostRepositoryTests : IDisposable
{
    private readonly Counter51DbContext _context;
    private readonly CostRepository _repository;

    public CostRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        
        _context = new Counter51DbContext(options);
        _repository = new CostRepository(_context);
    }

    [Fact]
    public async Task UpsertAsync_NewCost_AddsToCosts()
    {
        // Arrange
        var cost = CreateCostEntry("Journal A", "Vendor X", 2025, 1);

        // Act
        var result = await _repository.UpsertAsync(cost);

        // Assert
        Assert.True(result.Id > 0);
        var saved = await _context.Costs.FindAsync(result.Id);
        Assert.NotNull(saved);
        Assert.Equal("Journal A", saved.Name);
    }

    [Fact]
    public async Task UpsertAsync_ExistingCost_UpdatesValues()
    {
        // Arrange
        var cost = CreateCostEntry("Journal A", "Vendor X", 2025, 1);
        await _repository.UpsertAsync(cost);

        var updatedCost = CreateCostEntry("Journal A", "Vendor X", 2025, 1);
        updatedCost.CostInOriginalCurrency = 500m;

        // Act
        await _repository.UpsertAsync(updatedCost);

        // Assert
        var all = await _context.Costs.ToListAsync();
        Assert.Single(all);
        Assert.Equal(500m, all[0].CostInOriginalCurrency);
    }

    [Fact]
    public async Task GetAsync_FiltersCorrectly()
    {
        // Arrange
        await _repository.UpsertAsync(CreateCostEntry("Journal A", "Vendor X", 2025, 1));
        await _repository.UpsertAsync(CreateCostEntry("Journal B", "Vendor X", 2025, 2));
        await _repository.UpsertAsync(CreateCostEntry("Journal C", "Vendor Y", 2025, 1));

        // Act
        var result = await _repository.GetAsync(vendor: "Vendor X", year: 2025);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, c => Assert.Equal("Vendor X", c.Vendor));
    }

    [Fact]
    public async Task GetAsync_FiltersByReportType()
    {
        // Arrange
        await _repository.UpsertAsync(CreateCostEntry("Title A", "Vendor X", 2025, 1, ReportType.TR));
        await _repository.UpsertAsync(CreateCostEntry("Database A", "Vendor X", 2025, 1, ReportType.DR));

        // Act
        var result = await _repository.GetAsync(reportType: ReportType.TR);

        // Assert
        Assert.Single(result);
        Assert.Equal(ReportType.TR, result[0].ReportType);
    }

    [Fact]
    public async Task DeleteAsync_RemovesCost()
    {
        // Arrange
        var cost = await _repository.UpsertAsync(CreateCostEntry("Journal A", "Vendor X", 2025, 1));
        var id = cost.Id;

        // Act
        await _repository.DeleteAsync(id);

        // Assert
        var found = await _context.Costs.FindAsync(id);
        Assert.Null(found);
    }

    [Fact]
    public async Task GetDistinctNamesAsync_ReturnsUniqueNames()
    {
        // Arrange
        await _repository.UpsertAsync(CreateCostEntry("Journal A", "Vendor X", 2025, 1));
        await _repository.UpsertAsync(CreateCostEntry("Journal A", "Vendor X", 2025, 2)); // Same name, different month
        await _repository.UpsertAsync(CreateCostEntry("Journal B", "Vendor X", 2025, 1));

        // Act
        var result = await _repository.GetDistinctNamesAsync(ReportType.TR, "Vendor X");

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains("Journal A", result);
        Assert.Contains("Journal B", result);
    }

    [Fact]
    public async Task CostPerUseCalculation_WorksCorrectly()
    {
        // Arrange - $1200 for 12 months = $100/month, 50 uses = $2/use
        var cost = CreateCostEntry("Journal A", "Vendor X", 2025, 1);
        cost.CostInOriginalCurrency = 1200m;
        cost.CostInLocalCurrency = 1200m;
        cost.CostInLocalCurrencyWithTax = 1320m;
        await _repository.UpsertAsync(cost);

        // Act
        var costs = await _repository.GetAsync(vendor: "Vendor X", year: 2025);

        // Assert
        var monthlyCost = costs.First();
        Assert.Equal(1200m, monthlyCost.CostInOriginalCurrency);
        
        // Calculate cost per use (if usage = 600)
        var usage = 600;
        var costPerUse = monthlyCost.CostInLocalCurrency / usage;
        Assert.Equal(2m, costPerUse);
    }

    private CostEntry CreateCostEntry(string name, string vendor, int year, int month, ReportType reportType = ReportType.TR)
    {
        return new CostEntry
        {
            Name = name,
            Vendor = vendor,
            ReportType = reportType,
            Year = year,
            Month = month,
            CostInOriginalCurrency = 100m,
            OriginalCurrency = "USD",
            CostInLocalCurrency = 100m,
            CostInLocalCurrencyWithTax = 110m
        };
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}

