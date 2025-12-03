using Counter51.Core.Models.Reports;
using Counter51.Core.Models.Reports.StandardViews;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Import;
using Counter51.Infrastructure.Parsing;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Tests.Import;

public class ImportServiceTests : IDisposable
{
    private readonly Counter51DbContext _context;
    private readonly ImportService _importService;
    private readonly string _testDir;

    public ImportServiceTests()
    {
        var options = new DbContextOptionsBuilder<Counter51DbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        
        _context = new Counter51DbContext(options);
        _context.Database.OpenConnection();
        _context.Database.EnsureCreated();
        
        _importService = new ImportService(_context);
        
        _testDir = Path.Combine(Path.GetTempPath(), "Counter51Tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testDir);
    }

    [Fact]
    public async Task ImportTsvAsync_WithValidTRFile_ImportsTitleReports()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidTRTsv());

        // Act
        var result = await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        Assert.True(result.RecordsImported > 0);
        
        var records = await _context.TitleReports.ToListAsync();
        Assert.NotEmpty(records);
    }

    [Fact]
    public async Task ImportTsvAsync_WithValidDRFile_ImportsDatabaseReports()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "DR_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidDRTsv());

        // Act
        var result = await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var records = await _context.DatabaseReports.ToListAsync();
        Assert.NotEmpty(records);
    }

    [Fact]
    public async Task ImportTsvAsync_WithValidPRFile_ImportsPlatformReports()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "PR_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidPRTsv());

        // Act
        var result = await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var records = await _context.PlatformReports.ToListAsync();
        Assert.NotEmpty(records);
    }

    [Fact]
    public async Task ImportTsvAsync_SetsCorrectMetadata()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_metadata.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidTRTsv());

        // Act
        await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        var record = await _context.TitleReports.FirstAsync();
        Assert.Equal("TestVendor", record.Vendor);
        Assert.Equal("TR_metadata.tsv", record.FileName);
    }

    [Fact]
    public async Task ImportTsvAsync_WithDuplicateFile_DeletesOldRecords()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_dup.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidTRTsv());

        // Act - Import twice
        await _importService.ImportTsvAsync(filePath, "TestVendor");
        await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert - Should have same count
        var records = await _context.TitleReports.ToListAsync();
        Assert.Single(records);
    }

    [Fact]
    public async Task ImportTsvAsync_WithInvalidFile_ReturnsError()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "invalid.tsv");
        await File.WriteAllTextAsync(filePath, "Invalid content");

        // Act
        var result = await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task ImportTsvAsync_TR_J1_ImportsJournalRequests()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_J1_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidTR_J1Tsv());

        // Act
        var result = await _importService.ImportTsvAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var records = await _context.JournalRequestsReports.ToListAsync();
        Assert.NotEmpty(records);
    }

    private string CreateValidTRTsv()
    {
        return """
        Report_Name	Title Master Report
        Report_ID	TR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Total_Item_Requests
        Report_Filters	Begin_Date=2025-01-01; End_Date=2025-01-31
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	

        Title	Publisher	Publisher_ID	Platform	DOI	Proprietary_ID	ISBN	Print_ISSN	Online_ISSN	URI	Data_Type	Section_Type	YOP	Access_Type	Access_Method	Metric_Type	Reporting_Period_Total	Jan-2025
        Test Journal	Test Publisher		Test Platform	10.1234/test			1234-5678				Journal			Controlled	Regular	Total_Item_Requests	50	50
        """;
    }

    private string CreateValidDRTsv()
    {
        return """
        Report_Name	Database Master Report
        Report_ID	DR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Searches_Regular
        Report_Filters	Begin_Date=2025-01-01; End_Date=2025-01-31
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	

        Database	Publisher	Publisher_ID	Platform	Proprietary_ID	Data_Type	Access_Method	Metric_Type	Reporting_Period_Total	Jan-2025
        Test Database	Test Publisher		Test Platform			Database	Regular	Searches_Regular	100	100
        """;
    }

    private string CreateValidPRTsv()
    {
        return """
        Report_Name	Platform Master Report
        Report_ID	PR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Searches_Platform
        Report_Filters	Begin_Date=2025-01-01; End_Date=2025-01-31
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	

        Platform	Data_Type	Access_Method	Metric_Type	Reporting_Period_Total	Jan-2025
        Test Platform	Journal	Regular	Searches_Platform	75	75
        """;
    }

    private string CreateValidTR_J1Tsv()
    {
        return """
        Report_Name	Journal Requests (Controlled)
        Report_ID	TR_J1
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Total_Item_Requests;Unique_Item_Requests
        Report_Filters	Begin_Date=2025-01-01; End_Date=2025-01-31; Access_Type=Controlled; Access_Method=Regular
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	

        Title	Publisher	Publisher_ID	Platform	DOI	Proprietary_ID	Print_ISSN	Online_ISSN	URI	Metric_Type	Reporting_Period_Total	Jan-2025
        Test Journal	Test Publisher		Test Platform	10.1234/test			1234-5678		Total_Item_Requests	25	25
        """;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, recursive: true);
        }
        catch { }
        
        _context.Dispose();
    }
}

