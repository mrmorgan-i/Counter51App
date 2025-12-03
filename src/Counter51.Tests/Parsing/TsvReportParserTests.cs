using Counter51.Infrastructure.Parsing;

namespace Counter51.Tests.Parsing;

public class TsvReportParserTests
{
    private readonly TsvReportParser _parser = new();
    private readonly string _testDir;

    public TsvReportParserTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "Counter51Tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testDir);
    }

    [Fact]
    public async Task ParseAsync_WithValidTRFile_ReturnsCorrectRecords()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidTRTsv());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        Assert.Equal("TR", result.ReportType);
        Assert.True(result.TitleReports.Count > 0);
    }

    [Fact]
    public async Task ParseAsync_WithValidDRFile_ReturnsCorrectRecords()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "DR_test.tsv");
        await File.WriteAllTextAsync(filePath, CreateValidDRTsv());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        Assert.Equal("DR", result.ReportType);
        Assert.True(result.DatabaseReports.Count > 0);
    }

    [Fact]
    public async Task ParseAsync_WithMissingColumns_FailsToParseOrWarns()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_missing.tsv");
        await File.WriteAllTextAsync(filePath, CreateTsvWithMissingColumns());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.True(!result.Success || result.HasWarnings || result.TitleReports.Count == 0,
            "Parser should either fail, have warnings, or produce no records for invalid columns");
    }

    [Fact]
    public async Task ParseAsync_WithTooFewLines_ReturnsError()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "short.tsv");
        await File.WriteAllTextAsync(filePath, "Report_Name\tTest\n");

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.False(result.Success);
        Assert.Contains("too short", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ParseAsync_WithUnknownReportType_ReturnsError()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "unknown.tsv");
        await File.WriteAllTextAsync(filePath, CreateTsvWithUnknownReportType());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.False(result.Success);
        Assert.True(result.Error!.Contains("column headers") || result.Error.Contains("Unknown report type"));
    }

    [Fact]
    public async Task ParseAsync_ExtractsCorrectMetricCounts()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_counts.tsv");
        await File.WriteAllTextAsync(filePath, CreateTRWithKnownCounts());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var report = result.TitleReports.First();
        Assert.Equal(100, report.Count);
        Assert.Equal(1, report.Month);
        Assert.Equal(2025, report.Year);
    }

    [Fact]
    public async Task ParseAsync_HandlesMultipleMonths()
    {
        // Arrange
        var filePath = Path.Combine(_testDir, "TR_months.tsv");
        await File.WriteAllTextAsync(filePath, CreateTRWithMultipleMonths());

        // Act
        var result = await _parser.ParseAsync(filePath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        // Should have records for each month
        Assert.True(result.TitleReports.Count >= 2);
        
        var months = result.TitleReports.Select(r => r.Month).Distinct().ToList();
        Assert.Contains(1, months);
        Assert.Contains(2, months);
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

    private string CreateTsvWithMissingColumns()
    {
        return """
        Report_Name	Title Master Report
        Report_ID	TR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Total_Item_Requests
        Report_Filters	
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	
        
        WrongColumn	Publisher	Jan-2025
        Test	Test Publisher	50
        """;
    }

    private string CreateTsvWithUnknownReportType()
    {
        return """
        Report_Name	Unknown Report
        Report_ID	XX
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	
        Report_Filters	
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	
        
        Column1	Column2	Jan-2025
        Value1	Value2	10
        """;
    }

    private string CreateTRWithKnownCounts()
    {
        return """
        Report_Name	Title Master Report
        Report_ID	TR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Total_Item_Requests
        Report_Filters	
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-01-31
        Created	2025-02-01
        Created_By	Test
        Registry_Record	
        
        Title	Publisher	Publisher_ID	Platform	DOI	Proprietary_ID	ISBN	Print_ISSN	Online_ISSN	URI	Data_Type	Section_Type	YOP	Access_Type	Access_Method	Metric_Type	Reporting_Period_Total	Jan-2025
        Known Count Journal	Publisher		Platform								Journal			Controlled	Regular	Total_Item_Requests	100	100
        """;
    }

    private string CreateTRWithMultipleMonths()
    {
        return """
        Report_Name	Title Master Report
        Report_ID	TR
        Release	5.1
        Institution_Name	Test Institution
        Institution_ID	
        Metric_Types	Total_Item_Requests
        Report_Filters	
        Report_Attributes	
        Exceptions	
        Reporting_Period	Begin_Date=2025-01-01; End_Date=2025-02-28
        Created	2025-03-01
        Created_By	Test
        Registry_Record	
        
        Title	Publisher	Publisher_ID	Platform	DOI	Proprietary_ID	ISBN	Print_ISSN	Online_ISSN	URI	Data_Type	Section_Type	YOP	Access_Type	Access_Method	Metric_Type	Reporting_Period_Total	Jan-2025	Feb-2025
        Multi Month Journal	Publisher		Platform								Journal			Controlled	Regular	Total_Item_Requests	150	50	100
        """;
    }

    private void Cleanup()
    {
        try
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, recursive: true);
        }
        catch { }
    }
}

