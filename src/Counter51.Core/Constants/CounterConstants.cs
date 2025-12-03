namespace Counter51.Core.Constants;

/// <summary>
/// COUNTER 5.1 Constants and Configuration Values
/// </summary>
public static class CounterConstants
{
    public const string Release = "5.1";

    public static readonly string[] MonthNames =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    ];

    public static readonly string[] MonthAbbreviations =
    [
        "Jan", "Feb", "Mar", "Apr", "May", "Jun",
        "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
    ];

    public static readonly string[] Currencies =
    [
        "USD", "EUR", "GBP", "JPY", "CAD", "AUD", "CHF", "CNY"
    ];

    public const int DefaultRequestInterval = 3;

    public const int DefaultRequestTimeout = 120;

    public const int DefaultConcurrentVendors = 2;

    public const int DefaultConcurrentReports = 2;

    public const string DefaultUserAgent = "Counter51App/1.0 (Windows)";

    public const string DefaultCurrency = "USD";

    public static readonly string[] MasterReportTypes = ["PR", "DR", "TR", "IR"];

    public static readonly ReportTypeInfo[] AllReportTypes =
    [
        // Master Reports
        new("PR", "Platform Report", "Master", "All platform-level usage data"),
        new("DR", "Database Report", "Master", "All database-level usage data"),
        new("TR", "Title Report", "Master", "All title-level usage data (journals, books, etc.)"),
        new("IR", "Item Report", "Master", "All item-level usage data (articles, chapters, etc.)"),

        // Platform Standard Views
        new("PR_P1", "Platform Usage", "PR Standard", "Platform-level usage by metric type"),

        // Database Standard Views
        new("DR_D1", "Database Search Usage", "DR Standard", "Database searches and result clicks"),
        new("DR_D2", "Database Access Denied", "DR Standard", "Access denied events for databases"),

        // Title Standard Views - Books
        new("TR_B1", "Book Requests", "TR Standard", "Book requests excluding Gold OA"),
        new("TR_B2", "Book Access Denied", "TR Standard", "Access denied events for books"),
        new("TR_B3", "Book Usage by Access Type", "TR Standard", "Book usage broken down by access type"),

        // Title Standard Views - Journals
        new("TR_J1", "Journal Requests", "TR Standard", "Journal article requests excluding Gold OA"),
        new("TR_J2", "Journal Access Denied", "TR Standard", "Access denied events for journals"),
        new("TR_J3", "Journal Usage by Access Type", "TR Standard", "Journal usage broken down by access type"),
        new("TR_J4", "Journal Requests by YOP", "TR Standard", "Journal requests broken down by year of publication"),

        // Item Standard Views
        new("IR_A1", "Article Requests", "IR Standard", "Journal article requests excluding Gold OA"),
        new("IR_M1", "Multimedia Requests", "IR Standard", "Multimedia item requests")
    ];

    public static ReportTypeInfo? GetReportInfo(string reportId)
    {
        return AllReportTypes.FirstOrDefault(r =>
            r.Id.Equals(reportId, StringComparison.OrdinalIgnoreCase));
    }

    public static string GetParentReportType(string reportId)
    {
        if (reportId.StartsWith("PR", StringComparison.OrdinalIgnoreCase)) return "PR";
        if (reportId.StartsWith("DR", StringComparison.OrdinalIgnoreCase)) return "DR";
        if (reportId.StartsWith("TR", StringComparison.OrdinalIgnoreCase)) return "TR";
        if (reportId.StartsWith("IR", StringComparison.OrdinalIgnoreCase)) return "IR";
        return reportId;
    }
}

public record ReportTypeInfo(string Id, string Name, string Category, string Description)
{
    public string DisplayText => $"{Id} - {Name}";

    public bool IsMaster => Category == "Master";
}

// COUNTER SUSHI Exception Codes
public static class SushiExceptionCodes
{
    public const int ServiceBusy = 1010;

    public const int ReportQueued = 1011;

    public const int NoDataForDates = 3030;

    public const int UsageNotReady = 3031;

    public const int UsageNotAudited = 3032;

    public const int PartialData = 3040;

    public const int ParameterNotRecognized = 3050;

    public const int InvalidDateArguments = 3060;

    public const int InvalidReportFilterValue = 3062;

    public static readonly int[] SuccessCodes = [0, 3030, 3031, 3032, 3040, 3050, 3060, 3062];

    public static readonly int[] RetryCodes = [1010, 1011];
}

public static class ReportHeaderFields
{
    public const string ReportName = "Report_Name";
    public const string ReportId = "Report_ID";
    public const string Release = "Release";
    public const string InstitutionName = "Institution_Name";
    public const string InstitutionId = "Institution_ID";
    public const string MetricTypes = "Metric_Types";
    public const string ReportFilters = "Report_Filters";
    public const string ReportAttributes = "Report_Attributes";
    public const string Exceptions = "Exceptions";
    public const string ReportingPeriod = "Reporting_Period";
    public const string Created = "Created";
    public const string CreatedBy = "Created_By";

    public const int MinHeaderRowCount = 12;

    public const int BlankRowCount = 1;
}
