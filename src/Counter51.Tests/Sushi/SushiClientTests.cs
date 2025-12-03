using Counter51.Core.Models;
using Counter51.Infrastructure.Sushi;

namespace Counter51.Tests.Sushi;

public class SushiClientTests
{
    [Fact]
    public void Constructor_SetsDefaultValues()
    {
        // Act
        using var client = new SushiClient();

        // Assert
        Assert.Equal(5, client.MaxQueuedRetries);
        Assert.Equal(30, client.QueuedRetryDelaySeconds);
        Assert.Equal(3, client.MaxErrorRetries);
        Assert.Equal(10, client.BaseBackoffDelaySeconds);
    }

    [Fact]
    public async Task FetchReportAsync_WithNoBaseUrl_ReturnsError()
    {
        // Arrange
        using var client = new SushiClient();
        var vendor = new Vendor
        {
            Name = "Test Vendor",
            BaseUrl = "" // Empty URL
        };

        // Act
        var result = await client.FetchReportAsync(vendor, "TR", DateTime.Now.AddMonths(-1), DateTime.Now);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("no SUSHI URL", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FetchReportAsync_WithCancellation_ReturnsCancelledResult()
    {
        // Arrange
        using var client = new SushiClient(timeoutSeconds: 30);
        var vendor = new Vendor
        {
            Name = "Test Vendor",
            BaseUrl = "https://example.com/sushi"
        };

        var cts = new CancellationTokenSource();
        cts.Cancel(); // Cancel immediately

        // Act
        var result = await client.FetchReportAsync(vendor, "TR", DateTime.Now.AddMonths(-1), DateTime.Now, cts.Token);

        // Assert
        Assert.True(result.Cancelled);
    }

    [Fact]
    public async Task CheckStatusAsync_WithNoBaseUrl_ReturnsFalse()
    {
        // Arrange
        using var client = new SushiClient();
        var vendor = new Vendor
        {
            Name = "Test Vendor",
            BaseUrl = ""
        };

        // Act
        var result = await client.CheckStatusAsync(vendor);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        // Arrange
        var client = new SushiClient();

        // Act & Assert - should not throw
        client.Dispose();
        client.Dispose(); // Double dispose should also not throw
    }

}

public class SushiResultTests
{
    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var result = new SushiResult();

        // Assert
        Assert.False(result.Success);
        Assert.False(result.Queued);
        Assert.False(result.Cancelled);
        Assert.Null(result.Error);
        Assert.Null(result.JsonData);
    }

    [Fact]
    public void CanSet_AllProperties()
    {
        // Arrange & Act
        var result = new SushiResult
        {
            Success = true,
            Queued = false,
            Cancelled = false,
            Error = null,
            ErrorDetails = null,
            Message = "Test message",
            JsonData = "{}",
            VendorName = "Test Vendor",
            ReportType = "TR",
            BeginDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 1, 31)
        };

        // Assert
        Assert.True(result.Success);
        Assert.Equal("Test message", result.Message);
        Assert.Equal("{}", result.JsonData);
        Assert.Equal("Test Vendor", result.VendorName);
        Assert.Equal("TR", result.ReportType);
    }
}

