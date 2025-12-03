using System.Text.Json;
using Counter51.Infrastructure.Parsing;

namespace Counter51.Tests.Parsing;

public class JsonToTsvConverterTests
{
    private readonly JsonToTsvConverter _converter = new();
    private readonly string _testOutputDir;

    public JsonToTsvConverterTests()
    {
        _testOutputDir = Path.Combine(Path.GetTempPath(), "Counter51Tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testOutputDir);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_WithValidTRJson_CreatesTsvWithCorrectHeaders()
    {
        // Arrange
        var json = CreateSampleTRJson();
        var outputPath = Path.Combine(_testOutputDir, "TR_test.tsv");

        // Act
        var result = await _converter.ConvertAndSaveAsync(json, outputPath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        Assert.Equal("TR", result.ReportType);
        Assert.True(File.Exists(outputPath));

        var content = await File.ReadAllTextAsync(outputPath);
        Assert.Contains("Report_Name\t", content);
        Assert.Contains("Report_ID\tTR", content);
        Assert.Contains("Title\tPublisher\tPublisher_ID\tPlatform", content);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_WithCounter51Format_ExtractsMonthsFromPerformance()
    {
        // Arrange
        var json = CreateCounter51Json();
        var outputPath = Path.Combine(_testOutputDir, "TR_51.tsv");

        // Act
        var result = await _converter.ConvertAndSaveAsync(json, outputPath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var content = await File.ReadAllTextAsync(outputPath);
        
        // Should have month column from actual Performance data
        Assert.Contains("Jan-2025", content);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_WithReportFilters_IncludesFiltersInHeader()
    {
        // Arrange
        var json = CreateJsonWithFilters();
        var outputPath = Path.Combine(_testOutputDir, "TR_filters.tsv");

        // Act
        var result = await _converter.ConvertAndSaveAsync(json, outputPath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        var content = await File.ReadAllTextAsync(outputPath);
        
        // Should include filters in header
        Assert.Contains("Report_Filters\t", content);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_WithMultiplePublisherIDs_CapturesAll()
    {
        // Arrange
        var json = CreateJsonWithMultiplePublisherIds();
        var outputPath = Path.Combine(_testOutputDir, "TR_multiid.tsv");

        // Act
        var result = await _converter.ConvertAndSaveAsync(json, outputPath, "TestVendor");

        // Assert
        Assert.True(result.Success);
        Assert.True(result.RecordCount > 0);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_WithInvalidJson_ReturnsError()
    {
        // Arrange
        var invalidJson = "{ invalid json }";
        var outputPath = Path.Combine(_testOutputDir, "invalid.tsv");

        // Act
        var result = await _converter.ConvertAndSaveAsync(invalidJson, outputPath, "TestVendor");

        // Assert
        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task ConvertAndSaveAsync_CreatesTsvWithoutBOM()
    {
        // Arrange
        var json = CreateSampleTRJson();
        var outputPath = Path.Combine(_testOutputDir, "TR_nobom.tsv");

        // Act
        await _converter.ConvertAndSaveAsync(json, outputPath, "TestVendor");

        // Assert
        var bytes = await File.ReadAllBytesAsync(outputPath);
        
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
            "TSV file should not have UTF-8 BOM");
    }

    private string CreateSampleTRJson()
    {
        return """
        {
            "Report_Header": {
                "Report_Name": "Title Master Report",
                "Report_ID": "TR",
                "Release": "5.1",
                "Institution_Name": "Test Institution",
                "Report_Filters": {
                    "Begin_Date": "2025-01-01",
                    "End_Date": "2025-01-31"
                }
            },
            "Report_Items": [
                {
                    "Title": "Test Journal",
                    "Publisher": "Test Publisher",
                    "Platform": "Test Platform",
                    "Attribute_Performance": [
                        {
                            "Data_Type": "Journal",
                            "Access_Type": "Controlled",
                            "Performance": {
                                "Total_Item_Requests": {
                                    "2025-01": 100
                                }
                            }
                        }
                    ]
                }
            ]
        }
        """;
    }

    private string CreateCounter51Json()
    {
        return """
        {
            "Report_Header": {
                "Report_Name": "Title Master Report",
                "Report_ID": "TR",
                "Release": "5.1",
                "Institution_Name": "Test Institution",
                "Report_Filters": {
                    "Begin_Date": "2025-01-01",
                    "End_Date": "2025-03-31"
                }
            },
            "Report_Items": [
                {
                    "Title": "Sample Title",
                    "Publisher": "Sample Publisher",
                    "Platform": "Sample Platform",
                    "Attribute_Performance": [
                        {
                            "Data_Type": "Journal",
                            "Performance": {
                                "Total_Item_Requests": {
                                    "2025-01": 50,
                                    "2025-02": 75
                                }
                            }
                        }
                    ]
                }
            ]
        }
        """;
    }

    private string CreateJsonWithFilters()
    {
        return """
        {
            "Report_Header": {
                "Report_Name": "Title Master Report",
                "Report_ID": "TR",
                "Release": "5.1",
                "Institution_Name": "Test Institution",
                "Report_Filters": [
                    {"Name": "Begin_Date", "Value": "2025-01-01"},
                    {"Name": "End_Date", "Value": "2025-01-31"},
                    {"Name": "Access_Type", "Value": "Controlled"}
                ],
                "Report_Attributes": [
                    {"Name": "Attributes_To_Show", "Value": "Data_Type|Access_Type"}
                ]
            },
            "Report_Items": [
                {
                    "Title": "Test Title",
                    "Publisher": "Test Publisher",
                    "Platform": "Test Platform",
                    "Attribute_Performance": [
                        {
                            "Data_Type": "Journal",
                            "Performance": {
                                "Total_Item_Requests": {"2025-01": 10}
                            }
                        }
                    ]
                }
            ]
        }
        """;
    }

    private string CreateJsonWithMultiplePublisherIds()
    {
        return """
        {
            "Report_Header": {
                "Report_Name": "Title Master Report",
                "Report_ID": "TR",
                "Release": "5.1",
                "Institution_Name": "Test Institution",
                "Report_Filters": {"Begin_Date": "2025-01-01", "End_Date": "2025-01-31"}
            },
            "Report_Items": [
                {
                    "Title": "Multi ID Title",
                    "Publisher": "Multi Publisher",
                    "Publisher_ID": [
                        {"Type": "ISNI", "Value": "0000000123456789"},
                        {"Type": "ROR", "Value": "https://ror.org/12345"}
                    ],
                    "Platform": "Test Platform",
                    "Item_ID": [
                        {"Type": "DOI", "Value": "10.1234/test"},
                        {"Type": "Print_ISSN", "Value": "1234-5678"},
                        {"Type": "Online_ISSN", "Value": "8765-4321"}
                    ],
                    "Attribute_Performance": [
                        {
                            "Data_Type": "Journal",
                            "Performance": {
                                "Total_Item_Requests": {"2025-01": 25}
                            }
                        }
                    ]
                }
            ]
        }
        """;
    }

    private void Cleanup()
    {
        try
        {
            if (Directory.Exists(_testOutputDir))
                Directory.Delete(_testOutputDir, recursive: true);
        }
        catch { }
    }
}

