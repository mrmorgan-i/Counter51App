using Counter51.Core.Constants;

namespace Counter51.Core.Models;

/// <summary>
/// Application settings model
/// </summary>
public class AppSettings
{
    public string YearlyDirectory { get; set; } = "./yearly_files/";

    public string OtherDirectory { get; set; } = "./other_files/";

    public int RequestInterval { get; set; } = CounterConstants.DefaultRequestInterval;

    public int RequestTimeout { get; set; } = CounterConstants.DefaultRequestTimeout;

    public int ConcurrentVendors { get; set; } = CounterConstants.DefaultConcurrentVendors;

    public int ConcurrentReports { get; set; } = CounterConstants.DefaultConcurrentReports;

    public string UserAgent { get; set; } = CounterConstants.DefaultUserAgent;

    public string DefaultCurrency { get; set; } = CounterConstants.DefaultCurrency;

    public bool ShowDebugMessages { get; set; } = false;

    public string Theme { get; set; } = "System";
}

