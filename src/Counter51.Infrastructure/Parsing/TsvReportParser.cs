using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Counter51.Core.Enums;
using Counter51.Core.Models.Reports;
using Counter51.Core.Models.Reports.StandardViews;
using Serilog;

namespace Counter51.Infrastructure.Parsing;

/// <summary>
/// Parser for COUNTER 5.1 TSV report files
/// </summary>
public class TsvReportParser
{
    // Known column header starters
    private static readonly string[] ColumnHeaderStarters = { "Title", "Database", "Platform", "Item" };

    public async Task<ParseResult> ParseAsync(string filePath, string vendorName)
    {
        var result = new ParseResult
        {
            FileName = Path.GetFileName(filePath),
            VendorName = vendorName
        };

        try
        {
            var lines = await File.ReadAllLinesAsync(filePath);
            
            Log.Debug("Parsing TSV file {File} with {LineCount} lines", filePath, lines.Length);

            if (lines.Length < 5)
            {
                result.Error = $"File too short ({lines.Length} lines) to be a valid COUNTER report";
                Log.Warning("File too short: {File} has {Lines} lines", filePath, lines.Length);
                return result;
            }

            // Dynamically find column header row
            int columnHeaderIndex = FindColumnHeaderIndex(lines);
            
            if (columnHeaderIndex < 0)
            {
                result.Error = "Could not find column headers in file (expected row starting with Title, Database, Platform, or Item)";
                Log.Warning("No column headers found in: {File}", filePath);
                return result;
            }
            
            Log.Debug("Found column headers at line {LineNum}", columnHeaderIndex);

            var headerLines = lines.Take(columnHeaderIndex)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToArray();
            var header = ParseHeader(headerLines);
            result.ReportType = header.ReportId;
            result.ReportingPeriod = header.ReportingPeriod;
            
            Log.Debug("Parsed header: ReportType={ReportType}", header.ReportId);

            var columnHeaderLine = lines[columnHeaderIndex];
            var columns = columnHeaderLine.Split('\t');
            
            Log.Debug("Column headers at line {LineNum}: {FirstCol}...", columnHeaderIndex, columns.FirstOrDefault());

            // Validate required columns exist for report type
            var validationErrors = ValidateColumns(header.ReportId, columns);
            if (validationErrors.Count > 0)
            {
                foreach (var error in validationErrors)
                {
                    Log.Warning("Column validation warning for {File}: {Error}", filePath, error);
                }
                result.ValidationWarnings = validationErrors;
            }

            // Parse data rows
            var dataLines = lines.Skip(columnHeaderIndex + 1).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            
            Log.Debug("Found {DataLineCount} data lines", dataLines.Count);

            if (dataLines.Count == 0)
            {
                Log.Warning("No data rows found in {File}", filePath);
                result.ValidationWarnings ??= new List<string>();
                result.ValidationWarnings.Add("No data rows found in file");
            }

            switch (header.ReportId.ToUpperInvariant())
            {
                // Master Reports
                case "PR":
                    result.PlatformReports = ParsePlatformReports(columns, dataLines, vendorName, result.FileName, header);
                    break;
                case "DR":
                    result.DatabaseReports = ParseDatabaseReports(columns, dataLines, vendorName, result.FileName, header);
                    break;
                case "TR":
                    result.TitleReports = ParseTitleReports(columns, dataLines, vendorName, result.FileName, header);
                    break;
                case "IR":
                    result.ItemReports = ParseItemReports(columns, dataLines, vendorName, result.FileName, header);
                    break;

                // Platform Standard Views
                case "PR_P1":
                    result.PlatformUsageReports = ParsePlatformUsage(columns, dataLines, vendorName, result.FileName);
                    break;

                // Database Standard Views
                case "DR_D1":
                    result.DatabaseSearchUsageReports = ParseDatabaseSearchUsage(columns, dataLines, vendorName, result.FileName);
                    break;
                case "DR_D2":
                    result.DatabaseAccessDeniedReports = ParseDatabaseAccessDenied(columns, dataLines, vendorName, result.FileName);
                    break;

                // Book Standard Views (TR_B*)
                case "TR_B1":
                    result.BookRequestsReports = ParseBookRequests(columns, dataLines, vendorName, result.FileName);
                    break;
                case "TR_B2":
                    result.BookAccessDeniedReports = ParseBookAccessDenied(columns, dataLines, vendorName, result.FileName);
                    break;
                case "TR_B3":
                    result.BookUsageByAccessTypeReports = ParseBookUsageByAccessType(columns, dataLines, vendorName, result.FileName);
                    break;

                // Journal Standard Views (TR_J*)
                case "TR_J1":
                    result.JournalRequestsReports = ParseJournalRequests(columns, dataLines, vendorName, result.FileName);
                    break;
                case "TR_J2":
                    result.JournalAccessDeniedReports = ParseJournalAccessDenied(columns, dataLines, vendorName, result.FileName);
                    break;
                case "TR_J3":
                    result.JournalUsageByAccessTypeReports = ParseJournalUsageByAccessType(columns, dataLines, vendorName, result.FileName);
                    break;
                case "TR_J4":
                    result.JournalRequestsByYopReports = ParseJournalRequestsByYop(columns, dataLines, vendorName, result.FileName);
                    break;

                // Item Standard Views
                case "IR_A1":
                    result.ArticleRequestsReports = ParseArticleRequests(columns, dataLines, vendorName, result.FileName);
                    break;
                case "IR_M1":
                    result.MultimediaRequestsReports = ParseMultimediaRequests(columns, dataLines, vendorName, result.FileName);
                    break;

                default:
                    result.Error = $"Unknown report type: {header.ReportId}";
                    break;
            }

            result.Success = string.IsNullOrEmpty(result.Error);
            Log.Information("Parsed {ReportType} report: {Count} records from {File}",
                result.ReportType,
                result.TotalRecords,
                result.FileName);
        }
        catch (Exception ex)
        {
            result.Error = $"Parse error: {ex.Message}";
            Log.Error(ex, "Failed to parse {File}", filePath);
        }

        return result;
    }

    // Find the column header row index by looking for known column starters
    private static int FindColumnHeaderIndex(string[] lines)
    {
        for (int i = 0; i < lines.Length && i < 20; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;
            
            foreach (var starter in ColumnHeaderStarters)
            {
                if (line.StartsWith(starter + "\t", StringComparison.OrdinalIgnoreCase) ||
                    line.Equals(starter, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }
        
        return -1;
    }

    private ReportHeader ParseHeader(string[] headerLines)
    {
        var header = new ReportHeader();

        foreach (var line in headerLines)
        {
            var parts = line.Split('\t', 2);
            if (parts.Length < 2) continue;

            var key = parts[0].Trim();
            var value = parts[1].Trim();

            switch (key)
            {
                case "Report_Name":
                    header.ReportName = value;
                    break;
                case "Report_ID":
                    header.ReportId = value;
                    break;
                case "Release":
                    header.Release = value;
                    break;
                case "Institution_Name":
                    header.InstitutionName = value;
                    break;
                case "Reporting_Period":
                    header.ReportingPeriod = value;
                    break;
                case "Created":
                    header.Created = value;
                    break;
                case "Created_By":
                    header.CreatedBy = value;
                    break;
                case "Registry_Record":
                    header.RegistryRecord = value;
                    break;
            }
        }

        return header;
    }

    // Validate that required columns exist for the report type
    private List<string> ValidateColumns(string reportType, string[] columns)
    {
        var errors = new List<string>();
        var columnSet = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);

        var requiredColumns = reportType.ToUpperInvariant() switch
        {
            // Master Reports
            "PR" => new[] { "Platform", "Metric_Type" },
            "DR" => new[] { "Database", "Platform", "Metric_Type" },
            "TR" => new[] { "Title", "Platform", "Metric_Type" },
            "IR" => new[] { "Item", "Platform", "Metric_Type" },
            
            // Platform Standard Views
            "PR_P1" => new[] { "Platform", "Metric_Type" },
            
            // Database Standard Views
            "DR_D1" => new[] { "Database", "Platform", "Metric_Type" },
            "DR_D2" => new[] { "Database", "Platform", "Metric_Type" },
            
            // Book Standard Views
            "TR_B1" => new[] { "Title", "Platform", "Metric_Type" },
            "TR_B2" => new[] { "Title", "Platform", "Metric_Type" },
            "TR_B3" => new[] { "Title", "Platform", "Metric_Type" },
            
            // Journal Standard Views
            "TR_J1" => new[] { "Title", "Platform", "Metric_Type" },
            "TR_J2" => new[] { "Title", "Platform", "Metric_Type" },
            "TR_J3" => new[] { "Title", "Platform", "Metric_Type" },
            "TR_J4" => new[] { "Title", "Platform", "Metric_Type" },
            
            // Item Standard Views
            "IR_A1" => new[] { "Item", "Platform", "Metric_Type" },
            "IR_M1" => new[] { "Item", "Platform", "Metric_Type" },
            
            _ => Array.Empty<string>()
        };

        foreach (var required in requiredColumns)
        {
            if (!columnSet.Contains(required))
            {
                errors.Add($"Missing required column: {required}");
            }
        }

        var hasMonthColumn = columns.Any(c => 
            c.Length >= 8 && 
            c.Contains('-') && 
            char.IsLetter(c[0]) && 
            char.IsDigit(c[c.Length - 1]));

        if (!hasMonthColumn)
        {
            errors.Add("No month columns found (expected format: MMM-yyyy like Jan-2025)");
        }

        // Warn about common metric types if Metric_Type column exists but may have unusual values
        var metricTypeIdx = Array.FindIndex(columns, c => c.Equals("Metric_Type", StringComparison.OrdinalIgnoreCase));
        if (metricTypeIdx < 0)
        {
            errors.Add("Metric_Type column not found - usage data cannot be properly categorized");
        }

        return errors;
    }

    private List<(int Year, int Month)> ParseMonthColumns(string[] columns)
    {
        var months = new List<(int Year, int Month)>();
        var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        foreach (var col in columns)
        {
            foreach (var (monthName, index) in monthNames.Select((m, i) => (m, i + 1)))
            {
                if (col.StartsWith(monthName, StringComparison.OrdinalIgnoreCase))
                {
                    var yearPart = col.Split('-', ' ').LastOrDefault();
                    if (int.TryParse(yearPart, out var year))
                    {
                        months.Add((year, index));
                    }
                    break;
                }
            }
        }

        return months;
    }

    private int GetColumnIndex(string[] columns, string name)
    {
        for (int i = 0; i < columns.Length; i++)
        {
            if (columns[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private string GetValue(string[] values, int index)
    {
        if (index < 0 || index >= values.Length)
            return string.Empty;
        return values[index]?.Trim() ?? string.Empty;
    }

    private int GetIntValue(string[] values, int index)
    {
        var str = GetValue(values, index);
        return int.TryParse(str, out var val) ? val : 0;
    }

    #region Platform Reports (PR)

    private List<PlatformReport> ParsePlatformReports(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName, ReportHeader header)
    {
        var records = new List<PlatformReport>();

        var platformIdx = GetColumnIndex(columns, "Platform");
        var dataTypeIdx = GetColumnIndex(columns, "Data_Type");
        var accessMethodIdx = GetColumnIndex(columns, "Access_Method");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var platform = GetValue(values, platformIdx);
            var dataType = GetValue(values, dataTypeIdx);
            var accessMethod = GetValue(values, accessMethodIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new PlatformReport
                {
                    Vendor = vendor,
                    Platform = platform,
                    DataType = string.IsNullOrEmpty(dataType) ? null : dataType,
                    AccessMethod = string.IsNullOrEmpty(accessMethod) ? null : accessMethod,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Database Reports (DR)

    private List<DatabaseReport> ParseDatabaseReports(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName, ReportHeader header)
    {
        var records = new List<DatabaseReport>();

        var databaseIdx = GetColumnIndex(columns, "Database");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var dataTypeIdx = GetColumnIndex(columns, "Data_Type");
        var accessMethodIdx = GetColumnIndex(columns, "Access_Method");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var databaseName = GetValue(values, databaseIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var dataType = GetValue(values, dataTypeIdx);
            var accessMethod = GetValue(values, accessMethodIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new DatabaseReport
                {
                    Vendor = vendor,
                    DatabaseName = databaseName,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    DataType = string.IsNullOrEmpty(dataType) ? null : dataType,
                    AccessMethod = string.IsNullOrEmpty(accessMethod) ? null : accessMethod,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Title Reports (TR)

    private List<TitleReport> ParseTitleReports(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName, ReportHeader header)
    {
        var records = new List<TitleReport>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var isbnIdx = GetColumnIndex(columns, "ISBN");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var dataTypeIdx = GetColumnIndex(columns, "Data_Type");
        var sectionTypeIdx = GetColumnIndex(columns, "Section_Type");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var accessTypeIdx = GetColumnIndex(columns, "Access_Type");
        var accessMethodIdx = GetColumnIndex(columns, "Access_Method");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var isbn = GetValue(values, isbnIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var dataType = GetValue(values, dataTypeIdx);
            var sectionType = GetValue(values, sectionTypeIdx);
            var yop = GetValue(values, yopIdx);
            var accessType = GetValue(values, accessTypeIdx);
            var accessMethod = GetValue(values, accessMethodIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new TitleReport
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Isbn = string.IsNullOrEmpty(isbn) ? null : isbn,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    DataType = string.IsNullOrEmpty(dataType) ? null : dataType,
                    SectionType = string.IsNullOrEmpty(sectionType) ? null : sectionType,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    AccessType = string.IsNullOrEmpty(accessType) ? null : accessType,
                    AccessMethod = string.IsNullOrEmpty(accessMethod) ? null : accessMethod,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Item Reports (IR)

    private List<ItemReport> ParseItemReports(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName, ReportHeader header)
    {
        var records = new List<ItemReport>();

        // Item identifiers
        var itemIdx = GetColumnIndex(columns, "Item");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var authorsIdx = GetColumnIndex(columns, "Authors");
        var publicationDateIdx = GetColumnIndex(columns, "Publication_Date");
        var articleVersionIdx = GetColumnIndex(columns, "Article_Version");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var isbnIdx = GetColumnIndex(columns, "ISBN");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        
        // Parent identifiers
        var parentTitleIdx = GetColumnIndex(columns, "Parent_Title");
        var parentAuthorsIdx = GetColumnIndex(columns, "Parent_Authors");
        var parentPublicationDateIdx = GetColumnIndex(columns, "Parent_Publication_Date");
        var parentArticleVersionIdx = GetColumnIndex(columns, "Parent_Article_Version");
        var parentDataTypeIdx = GetColumnIndex(columns, "Parent_Data_Type");
        var parentDoiIdx = GetColumnIndex(columns, "Parent_DOI");
        var parentProprietaryIdIdx = GetColumnIndex(columns, "Parent_Proprietary_ID");
        var parentIsbnIdx = GetColumnIndex(columns, "Parent_ISBN");
        var parentPrintIssnIdx = GetColumnIndex(columns, "Parent_Print_ISSN");
        var parentOnlineIssnIdx = GetColumnIndex(columns, "Parent_Online_ISSN");
        var parentUriIdx = GetColumnIndex(columns, "Parent_URI");
        
        // Attributes
        var dataTypeIdx = GetColumnIndex(columns, "Data_Type");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var accessTypeIdx = GetColumnIndex(columns, "Access_Type");
        var accessMethodIdx = GetColumnIndex(columns, "Access_Method");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var item = GetValue(values, itemIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var authors = GetValue(values, authorsIdx);
            var publicationDate = GetValue(values, publicationDateIdx);
            var articleVersion = GetValue(values, articleVersionIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var isbn = GetValue(values, isbnIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            
            // Parent values
            var parentTitle = GetValue(values, parentTitleIdx);
            var parentAuthors = GetValue(values, parentAuthorsIdx);
            var parentPublicationDate = GetValue(values, parentPublicationDateIdx);
            var parentArticleVersion = GetValue(values, parentArticleVersionIdx);
            var parentDataType = GetValue(values, parentDataTypeIdx);
            var parentDoi = GetValue(values, parentDoiIdx);
            var parentProprietaryId = GetValue(values, parentProprietaryIdIdx);
            var parentIsbn = GetValue(values, parentIsbnIdx);
            var parentPrintIssn = GetValue(values, parentPrintIssnIdx);
            var parentOnlineIssn = GetValue(values, parentOnlineIssnIdx);
            var parentUri = GetValue(values, parentUriIdx);
            
            var dataType = GetValue(values, dataTypeIdx);
            var yop = GetValue(values, yopIdx);
            var accessType = GetValue(values, accessTypeIdx);
            var accessMethod = GetValue(values, accessMethodIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new ItemReport
                {
                    Vendor = vendor,
                    Item = item,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Authors = string.IsNullOrEmpty(authors) ? null : authors,
                    PublicationDate = string.IsNullOrEmpty(publicationDate) ? null : publicationDate,
                    ArticleVersion = string.IsNullOrEmpty(articleVersion) ? null : articleVersion,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Isbn = string.IsNullOrEmpty(isbn) ? null : isbn,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    ParentTitle = string.IsNullOrEmpty(parentTitle) ? null : parentTitle,
                    ParentAuthors = string.IsNullOrEmpty(parentAuthors) ? null : parentAuthors,
                    ParentPublicationDate = string.IsNullOrEmpty(parentPublicationDate) ? null : parentPublicationDate,
                    ParentArticleVersion = string.IsNullOrEmpty(parentArticleVersion) ? null : parentArticleVersion,
                    ParentDataType = string.IsNullOrEmpty(parentDataType) ? null : parentDataType,
                    ParentDoi = string.IsNullOrEmpty(parentDoi) ? null : parentDoi,
                    ParentProprietaryId = string.IsNullOrEmpty(parentProprietaryId) ? null : parentProprietaryId,
                    ParentIsbn = string.IsNullOrEmpty(parentIsbn) ? null : parentIsbn,
                    ParentPrintIssn = string.IsNullOrEmpty(parentPrintIssn) ? null : parentPrintIssn,
                    ParentOnlineIssn = string.IsNullOrEmpty(parentOnlineIssn) ? null : parentOnlineIssn,
                    ParentUri = string.IsNullOrEmpty(parentUri) ? null : parentUri,
                    DataType = string.IsNullOrEmpty(dataType) ? null : dataType,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    AccessType = string.IsNullOrEmpty(accessType) ? null : accessType,
                    AccessMethod = string.IsNullOrEmpty(accessMethod) ? null : accessMethod,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: PR_P1 - Platform Usage

    private List<PlatformUsage> ParsePlatformUsage(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<PlatformUsage>();

        var platformIdx = GetColumnIndex(columns, "Platform");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var platform = GetValue(values, platformIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new PlatformUsage
                {
                    Vendor = vendor,
                    Platform = platform,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: DR_D1 - Database Search Usage

    private List<DatabaseSearchUsage> ParseDatabaseSearchUsage(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<DatabaseSearchUsage>();

        var databaseIdx = GetColumnIndex(columns, "Database");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var databaseName = GetValue(values, databaseIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new DatabaseSearchUsage
                {
                    Vendor = vendor,
                    DatabaseName = databaseName,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: DR_D2 - Database Access Denied

    private List<DatabaseAccessDenied> ParseDatabaseAccessDenied(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<DatabaseAccessDenied>();

        var databaseIdx = GetColumnIndex(columns, "Database");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var databaseName = GetValue(values, databaseIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new DatabaseAccessDenied
                {
                    Vendor = vendor,
                    DatabaseName = databaseName,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_B1 - Book Requests

    private List<BookRequests> ParseBookRequests(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<BookRequests>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var isbnIdx = GetColumnIndex(columns, "ISBN");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var isbn = GetValue(values, isbnIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var yop = GetValue(values, yopIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new BookRequests
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Isbn = string.IsNullOrEmpty(isbn) ? null : isbn,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_B2 - Book Access Denied

    private List<BookAccessDenied> ParseBookAccessDenied(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<BookAccessDenied>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var isbnIdx = GetColumnIndex(columns, "ISBN");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var isbn = GetValue(values, isbnIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var yop = GetValue(values, yopIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new BookAccessDenied
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Isbn = string.IsNullOrEmpty(isbn) ? null : isbn,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_B3 - Book Usage by Access Type

    private List<BookUsageByAccessType> ParseBookUsageByAccessType(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<BookUsageByAccessType>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var isbnIdx = GetColumnIndex(columns, "ISBN");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var accessTypeIdx = GetColumnIndex(columns, "Access_Type");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var isbn = GetValue(values, isbnIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var yop = GetValue(values, yopIdx);
            var accessType = GetValue(values, accessTypeIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new BookUsageByAccessType
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Isbn = string.IsNullOrEmpty(isbn) ? null : isbn,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    AccessType = string.IsNullOrEmpty(accessType) ? null : accessType,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_J1 - Journal Requests

    private List<JournalRequests> ParseJournalRequests(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<JournalRequests>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new JournalRequests
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_J2 - Journal Access Denied

    private List<JournalAccessDenied> ParseJournalAccessDenied(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<JournalAccessDenied>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new JournalAccessDenied
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_J3 - Journal Usage by Access Type

    private List<JournalUsageByAccessType> ParseJournalUsageByAccessType(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<JournalUsageByAccessType>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var accessTypeIdx = GetColumnIndex(columns, "Access_Type");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var accessType = GetValue(values, accessTypeIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new JournalUsageByAccessType
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    AccessType = string.IsNullOrEmpty(accessType) ? null : accessType,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: TR_J4 - Journal Requests by YOP

    private List<JournalRequestsByYop> ParseJournalRequestsByYop(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<JournalRequestsByYop>();

        var titleIdx = GetColumnIndex(columns, "Title");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var title = GetValue(values, titleIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var yop = GetValue(values, yopIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new JournalRequestsByYop
                {
                    Vendor = vendor,
                    Title = title,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: IR_A1 - Article Requests

    private List<ArticleRequests> ParseArticleRequests(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<ArticleRequests>();

        // Item fields
        var itemIdx = GetColumnIndex(columns, "Item");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var authorsIdx = GetColumnIndex(columns, "Authors");
        var publicationDateIdx = GetColumnIndex(columns, "Publication_Date");
        var articleVersionIdx = GetColumnIndex(columns, "Article_Version");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var printIssnIdx = GetColumnIndex(columns, "Print_ISSN");
        var onlineIssnIdx = GetColumnIndex(columns, "Online_ISSN");
        var uriIdx = GetColumnIndex(columns, "URI");
        
        // Parent fields
        var parentTitleIdx = GetColumnIndex(columns, "Parent_Title");
        var parentAuthorsIdx = GetColumnIndex(columns, "Parent_Authors");
        var parentArticleVersionIdx = GetColumnIndex(columns, "Parent_Article_Version");
        var parentDoiIdx = GetColumnIndex(columns, "Parent_DOI");
        var parentProprietaryIdIdx = GetColumnIndex(columns, "Parent_Proprietary_ID");
        var parentPrintIssnIdx = GetColumnIndex(columns, "Parent_Print_ISSN");
        var parentOnlineIssnIdx = GetColumnIndex(columns, "Parent_Online_ISSN");
        var parentUriIdx = GetColumnIndex(columns, "Parent_URI");
        
        var yopIdx = GetColumnIndex(columns, "YOP");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var item = GetValue(values, itemIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var authors = GetValue(values, authorsIdx);
            var publicationDate = GetValue(values, publicationDateIdx);
            var articleVersion = GetValue(values, articleVersionIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var printIssn = GetValue(values, printIssnIdx);
            var onlineIssn = GetValue(values, onlineIssnIdx);
            var uri = GetValue(values, uriIdx);
            var parentTitle = GetValue(values, parentTitleIdx);
            var parentAuthors = GetValue(values, parentAuthorsIdx);
            var parentArticleVersion = GetValue(values, parentArticleVersionIdx);
            var parentDoi = GetValue(values, parentDoiIdx);
            var parentProprietaryId = GetValue(values, parentProprietaryIdIdx);
            var parentPrintIssn = GetValue(values, parentPrintIssnIdx);
            var parentOnlineIssn = GetValue(values, parentOnlineIssnIdx);
            var parentUri = GetValue(values, parentUriIdx);
            var yop = GetValue(values, yopIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new ArticleRequests
                {
                    Vendor = vendor,
                    Item = item,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Authors = string.IsNullOrEmpty(authors) ? null : authors,
                    PublicationDate = string.IsNullOrEmpty(publicationDate) ? null : publicationDate,
                    ArticleVersion = string.IsNullOrEmpty(articleVersion) ? null : articleVersion,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    PrintIssn = string.IsNullOrEmpty(printIssn) ? null : printIssn,
                    OnlineIssn = string.IsNullOrEmpty(onlineIssn) ? null : onlineIssn,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    ParentTitle = string.IsNullOrEmpty(parentTitle) ? null : parentTitle,
                    ParentAuthors = string.IsNullOrEmpty(parentAuthors) ? null : parentAuthors,
                    ParentArticleVersion = string.IsNullOrEmpty(parentArticleVersion) ? null : parentArticleVersion,
                    ParentDoi = string.IsNullOrEmpty(parentDoi) ? null : parentDoi,
                    ParentProprietaryId = string.IsNullOrEmpty(parentProprietaryId) ? null : parentProprietaryId,
                    ParentPrintIssn = string.IsNullOrEmpty(parentPrintIssn) ? null : parentPrintIssn,
                    ParentOnlineIssn = string.IsNullOrEmpty(parentOnlineIssn) ? null : parentOnlineIssn,
                    ParentUri = string.IsNullOrEmpty(parentUri) ? null : parentUri,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion

    #region Standard View: IR_M1 - Multimedia Requests

    private List<MultimediaRequests> ParseMultimediaRequests(string[] columns, IEnumerable<string> dataLines,
        string vendor, string fileName)
    {
        var records = new List<MultimediaRequests>();

        var itemIdx = GetColumnIndex(columns, "Item");
        var publisherIdx = GetColumnIndex(columns, "Publisher");
        var publisherIdIdx = GetColumnIndex(columns, "Publisher_ID");
        var platformIdx = GetColumnIndex(columns, "Platform");
        var doiIdx = GetColumnIndex(columns, "DOI");
        var proprietaryIdIdx = GetColumnIndex(columns, "Proprietary_ID");
        var uriIdx = GetColumnIndex(columns, "URI");
        var dataTypeIdx = GetColumnIndex(columns, "Data_Type");
        var yopIdx = GetColumnIndex(columns, "YOP");
        var metricTypeIdx = GetColumnIndex(columns, "Metric_Type");

        var monthColumns = ParseMonthColumns(columns);
        var monthStartIdx = Array.FindIndex(columns, c => c.Contains("-") && char.IsDigit(c.Last()));

        foreach (var line in dataLines)
        {
            var values = line.Split('\t');
            if (values.Length <= metricTypeIdx) continue;

            var item = GetValue(values, itemIdx);
            var publisher = GetValue(values, publisherIdx);
            var publisherId = GetValue(values, publisherIdIdx);
            var platform = GetValue(values, platformIdx);
            var doi = GetValue(values, doiIdx);
            var proprietaryId = GetValue(values, proprietaryIdIdx);
            var uri = GetValue(values, uriIdx);
            var dataType = GetValue(values, dataTypeIdx);
            var yop = GetValue(values, yopIdx);
            var metricType = GetValue(values, metricTypeIdx);

            for (int i = 0; i < monthColumns.Count; i++)
            {
                var count = GetIntValue(values, monthStartIdx + i);
                if (count == 0) continue;

                records.Add(new MultimediaRequests
                {
                    Vendor = vendor,
                    Item = item,
                    Publisher = string.IsNullOrEmpty(publisher) ? null : publisher,
                    PublisherId = string.IsNullOrEmpty(publisherId) ? null : publisherId,
                    Platform = platform,
                    Doi = string.IsNullOrEmpty(doi) ? null : doi,
                    ProprietaryId = string.IsNullOrEmpty(proprietaryId) ? null : proprietaryId,
                    Uri = string.IsNullOrEmpty(uri) ? null : uri,
                    DataType = string.IsNullOrEmpty(dataType) ? null : dataType,
                    Yop = string.IsNullOrEmpty(yop) ? null : yop,
                    MetricType = metricType,
                    Year = monthColumns[i].Year,
                    Month = monthColumns[i].Month,
                    Count = count,
                    FileName = fileName,
                    ImportedAt = DateTime.UtcNow
                });
            }
        }

        return records;
    }

    #endregion
}

// Report header information
public class ReportHeader
{
    public string ReportName { get; set; } = string.Empty;
    public string ReportId { get; set; } = string.Empty;
    public string Release { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string ReportingPeriod { get; set; } = string.Empty;
    public string Created { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string RegistryRecord { get; set; } = string.Empty;
}

// Result of parsing a report file
public class ParseResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public List<string>? ValidationWarnings { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public string ReportingPeriod { get; set; } = string.Empty;

    // Master Reports
    public List<PlatformReport> PlatformReports { get; set; } = new();
    public List<DatabaseReport> DatabaseReports { get; set; } = new();
    public List<TitleReport> TitleReports { get; set; } = new();
    public List<ItemReport> ItemReports { get; set; } = new();

    // Standard Views - Platform
    public List<PlatformUsage> PlatformUsageReports { get; set; } = new();

    // Standard Views - Database
    public List<DatabaseSearchUsage> DatabaseSearchUsageReports { get; set; } = new();
    public List<DatabaseAccessDenied> DatabaseAccessDeniedReports { get; set; } = new();

    // Standard Views - Books
    public List<BookRequests> BookRequestsReports { get; set; } = new();
    public List<BookAccessDenied> BookAccessDeniedReports { get; set; } = new();
    public List<BookUsageByAccessType> BookUsageByAccessTypeReports { get; set; } = new();

    // Standard Views - Journals
    public List<JournalRequests> JournalRequestsReports { get; set; } = new();
    public List<JournalAccessDenied> JournalAccessDeniedReports { get; set; } = new();
    public List<JournalUsageByAccessType> JournalUsageByAccessTypeReports { get; set; } = new();
    public List<JournalRequestsByYop> JournalRequestsByYopReports { get; set; } = new();

    // Standard Views - Items
    public List<ArticleRequests> ArticleRequestsReports { get; set; } = new();
    public List<MultimediaRequests> MultimediaRequestsReports { get; set; } = new();

    public int TotalRecords =>
        PlatformReports.Count + DatabaseReports.Count + TitleReports.Count + ItemReports.Count +
        PlatformUsageReports.Count +
        DatabaseSearchUsageReports.Count + DatabaseAccessDeniedReports.Count +
        BookRequestsReports.Count + BookAccessDeniedReports.Count + BookUsageByAccessTypeReports.Count +
        JournalRequestsReports.Count + JournalAccessDeniedReports.Count + JournalUsageByAccessTypeReports.Count + JournalRequestsByYopReports.Count +
        ArticleRequestsReports.Count + MultimediaRequestsReports.Count;
    
    public bool HasWarnings => ValidationWarnings?.Count > 0;
}

