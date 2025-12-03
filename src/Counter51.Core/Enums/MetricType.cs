namespace Counter51.Core.Enums;

/// <summary>
/// COUNTER 5.1 Metric Types
/// </summary>
public static class MetricTypes
{
    // Search Metrics
    public const string SearchesAutomated = "Searches_Automated";
    public const string SearchesFederated = "Searches_Federated";
    public const string SearchesRegular = "Searches_Regular";
    public const string SearchesPlatform = "Searches_Platform";

    // Investigation Metrics
    public const string TotalItemInvestigations = "Total_Item_Investigations";
    public const string UniqueItemInvestigations = "Unique_Item_Investigations";
    public const string UniqueTitleInvestigations = "Unique_Title_Investigations";

    // Request Metrics
    public const string TotalItemRequests = "Total_Item_Requests";
    public const string UniqueItemRequests = "Unique_Item_Requests";
    public const string UniqueTitleRequests = "Unique_Title_Requests";

    // Access Denied Metrics
    public const string LimitExceeded = "Limit_Exceeded";
    public const string NoLicense = "No_License";

    // All valid metric types for Platform Reports
    public static readonly string[] PlatformMetrics =
    [
        SearchesPlatform,
        TotalItemInvestigations, TotalItemRequests,
        UniqueItemInvestigations, UniqueItemRequests,
        UniqueTitleInvestigations, UniqueTitleRequests
    ];

    // All valid metric types for Database Reports
    public static readonly string[] DatabaseMetrics =
    [
        SearchesAutomated, SearchesFederated, SearchesRegular,
        TotalItemInvestigations, TotalItemRequests,
        UniqueItemInvestigations, UniqueItemRequests,
        UniqueTitleInvestigations, UniqueTitleRequests,
        LimitExceeded, NoLicense
    ];

    // All valid metric types for Title Reports
    public static readonly string[] TitleMetrics =
    [
        TotalItemInvestigations, TotalItemRequests,
        UniqueItemInvestigations, UniqueItemRequests,
        UniqueTitleInvestigations, UniqueTitleRequests,
        LimitExceeded, NoLicense
    ];

    // All valid metric types for Item Reports
    public static readonly string[] ItemMetrics =
    [
        TotalItemInvestigations, TotalItemRequests,
        UniqueItemInvestigations, UniqueItemRequests,
        LimitExceeded, NoLicense
    ];
}

