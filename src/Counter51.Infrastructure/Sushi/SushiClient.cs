using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Counter51.Core.Models;
using Serilog;

namespace Counter51.Infrastructure.Sushi;

/// <summary>
/// COUNTER 5.1 SUSHI API client
/// </summary>
public class SushiClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private bool _disposed;

    public SushiClient(int timeoutSeconds = 120, string? userAgent = null)
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        _httpClient.DefaultRequestHeaders.Add("User-Agent",
            userAgent ?? "Counter51App/1.0 (Windows)");
    }
    public int MaxQueuedRetries { get; set; } = 5;

    public int QueuedRetryDelaySeconds { get; set; } = 30;

    public int MaxErrorRetries { get; set; } = 3;

    public int BaseBackoffDelaySeconds { get; set; } = 10;

    // Fetch a COUNTER report from a vendor with retry/backoff support
    public async Task<SushiResult> FetchReportAsync(
        Vendor vendor,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        CancellationToken ct = default)
    {
        var result = new SushiResult
        {
            VendorName = vendor.Name,
            ReportType = reportType,
            BeginDate = beginDate,
            EndDate = endDate
        };

        try
        {
            if (string.IsNullOrWhiteSpace(vendor.BaseUrl))
            {
                result.Error = "Vendor has no SUSHI URL configured";
                return result;
            }

            var url = BuildReportUrl(vendor.BaseUrl, reportType);
            var parameters = BuildParameters(vendor, beginDate, endDate);
            var fullUrl = $"{url}?{parameters}";

            Log.Information("Fetching {ReportType} from {VendorName}: {Url}",
                reportType, vendor.Name, fullUrl);

            HttpResponseMessage? response = null;
            int errorRetries = 0;
            
            // Retry loop for transient errors
            while (errorRetries <= MaxErrorRetries)
            {
                ct.ThrowIfCancellationRequested();
                
                response = await _httpClient.GetAsync(fullUrl, ct);

                // Handle rate limiting (429)
                if (response.StatusCode == (System.Net.HttpStatusCode)429)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = "Rate limited (429) - max retries exceeded";
                        result.ErrorDetails = await response.Content.ReadAsStringAsync(ct);
                        Log.Warning("Rate limited by {VendorName} - max retries exceeded", vendor.Name);
                        return result;
                    }

                    // Check for Retry-After header
                    var retryAfterSeconds = GetRetryAfterSeconds(response) ?? 
                        (BaseBackoffDelaySeconds * (int)Math.Pow(2, errorRetries - 1));
                    
                    Log.Warning("Rate limited (429) by {VendorName}. Waiting {Delay}s (retry {Retry}/{Max})",
                        vendor.Name, retryAfterSeconds, errorRetries, MaxErrorRetries);
                    
                    await Task.Delay(TimeSpan.FromSeconds(retryAfterSeconds), ct);
                    continue;
                }

                if ((int)response.StatusCode >= 500)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = $"Server error ({(int)response.StatusCode}) - max retries exceeded";
                        result.ErrorDetails = await response.Content.ReadAsStringAsync(ct);
                        Log.Warning("Server error from {VendorName} - max retries exceeded", vendor.Name);
                        return result;
                    }

                    var backoffDelay = BaseBackoffDelaySeconds * (int)Math.Pow(2, errorRetries - 1);
                    Log.Warning("Server error ({Status}) from {VendorName}. Waiting {Delay}s (retry {Retry}/{Max})",
                        (int)response.StatusCode, vendor.Name, backoffDelay, errorRetries, MaxErrorRetries);
                    
                    await Task.Delay(TimeSpan.FromSeconds(backoffDelay), ct);
                    continue;
                }

                // Exit loop
                break;
            }

            // Handle HTTP 202 (Accepted) - report queued for async processing
            if (response!.StatusCode == System.Net.HttpStatusCode.Accepted)
            {
                Log.Information("Report queued for async processing by {VendorName}. Will retry...", vendor.Name);
                
                for (int retry = 1; retry <= MaxQueuedRetries; retry++)
                {
                    ct.ThrowIfCancellationRequested();
                    
                    Log.Information("Waiting {Delay}s before retry {Retry}/{Max} for {VendorName}...",
                        QueuedRetryDelaySeconds, retry, MaxQueuedRetries, vendor.Name);
                    
                    await Task.Delay(TimeSpan.FromSeconds(QueuedRetryDelaySeconds), ct);
                    
                    response = await _httpClient.GetAsync(fullUrl, ct);
                    
                    if (response.StatusCode != System.Net.HttpStatusCode.Accepted)
                    {
                        Log.Information("Report ready on retry {Retry} for {VendorName}", retry, vendor.Name);
                        break;
                    }
                    
                    if (retry == MaxQueuedRetries)
                    {
                        result.Queued = true;
                        result.JsonData = await response.Content.ReadAsStringAsync(ct);
                        result.Message = $"Report still queued after {MaxQueuedRetries} retries. Try again later.";
                        Log.Warning("Report still queued after {Max} retries for {VendorName}", MaxQueuedRetries, vendor.Name);
                        return result;
                    }
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                result.Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                result.ErrorDetails = errorContent;

                Log.Error("SUSHI error for {VendorName}: {Status} - {Error}",
                    vendor.Name, response.StatusCode, errorContent);

                return result;
            }

            // Success
            result.Success = true;
            result.JsonData = await response.Content.ReadAsStringAsync(ct);

            Log.Information("Successfully fetched {ReportType} from {VendorName} ({Bytes} bytes)",
                reportType, vendor.Name, result.JsonData?.Length ?? 0);

            return result;
        }
        catch (HttpRequestException ex)
        {
            result.Error = $"Network error: {ex.Message}";
            Log.Error(ex, "Network error fetching from {VendorName}", vendor.Name);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            result.Error = "Request timed out";
            Log.Error("Timeout fetching from {VendorName}", vendor.Name);
        }
        catch (OperationCanceledException)
        {
            result.Error = "Request cancelled";
            result.Cancelled = true;
        }
        catch (Exception ex)
        {
            result.Error = $"Unexpected error: {ex.Message}";
            Log.Error(ex, "Error fetching from {VendorName}", vendor.Name);
        }

        return result;
    }

    // Parse Retry-After header value (seconds or HTTP date)
    private int? GetRetryAfterSeconds(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Retry-After", out var values))
        {
            var retryAfter = values.FirstOrDefault();
                if (retryAfter != null)
                {
                    if (int.TryParse(retryAfter, out var seconds))
                        return seconds;
                    
                    if (DateTimeOffset.TryParse(retryAfter, out var date))
                {
                    var delay = (int)(date - DateTimeOffset.UtcNow).TotalSeconds;
                    return delay > 0 ? delay : BaseBackoffDelaySeconds;
                }
            }
        }
        return null;
    }

    // Check if a vendor's SUSHI endpoint is available
    public async Task<bool> CheckStatusAsync(Vendor vendor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(vendor.BaseUrl))
            return false;

        try
        {
            var baseUrl = vendor.BaseUrl.TrimEnd('/');
            var statusUrl = baseUrl.Contains("/r51")
                ? $"{baseUrl}/status"
                : $"{baseUrl}/r51/status";
            
            var response = await _httpClient.GetAsync(statusUrl, ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    // Fetch a COUNTER report with custom parameters (for Special Reports)
    public async Task<SushiResult> FetchReportWithParamsAsync(
        Vendor vendor,
        string reportType,
        DateTime beginDate,
        DateTime endDate,
        Dictionary<string, string> customParameters,
        CancellationToken ct = default)
    {
        var result = new SushiResult
        {
            VendorName = vendor.Name,
            ReportType = reportType,
            BeginDate = beginDate,
            EndDate = endDate
        };

        try
        {
            if (string.IsNullOrWhiteSpace(vendor.BaseUrl))
            {
                result.Error = "Vendor has no SUSHI URL configured";
                return result;
            }

            var url = BuildReportUrl(vendor.BaseUrl, reportType);
            var parameters = BuildParametersWithCustom(vendor, beginDate, endDate, customParameters);
            var fullUrl = $"{url}?{parameters}";

            Log.Information("Fetching special {ReportType} from {VendorName}: {Url}",
                reportType, vendor.Name, fullUrl);

            HttpResponseMessage? response = null;
            int errorRetries = 0;
            
            // Retry loop for transient errors (429, 5xx)
            while (errorRetries <= MaxErrorRetries)
            {
                ct.ThrowIfCancellationRequested();
                
                response = await _httpClient.GetAsync(fullUrl, ct);

                if (response.StatusCode == (System.Net.HttpStatusCode)429)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = "Rate limited (429) - max retries exceeded";
                        return result;
                    }

                    var retryAfter = GetRetryAfterSeconds(response) ?? (BaseBackoffDelaySeconds * errorRetries);
                    Log.Warning("Rate limited by {VendorName}, waiting {Seconds}s (retry {Retry}/{MaxRetries})",
                        vendor.Name, retryAfter, errorRetries, MaxErrorRetries);
                    await Task.Delay(TimeSpan.FromSeconds(retryAfter), ct);
                    continue;
                }

                if ((int)response.StatusCode >= 500)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = $"Server error ({(int)response.StatusCode}) - max retries exceeded";
                        return result;
                    }

                    var backoffSeconds = BaseBackoffDelaySeconds * (int)Math.Pow(2, errorRetries - 1);
                    Log.Warning("Server error from {VendorName} ({StatusCode}), waiting {Seconds}s (retry {Retry}/{MaxRetries})",
                        vendor.Name, (int)response.StatusCode, backoffSeconds, errorRetries, MaxErrorRetries);
                    await Task.Delay(TimeSpan.FromSeconds(backoffSeconds), ct);
                    continue;
                }

                if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
                {
                    result.Queued = true;
                    Log.Information("Report queued by {VendorName}, waiting for processing...", vendor.Name);

                    for (int queueRetry = 0; queueRetry < MaxQueuedRetries; queueRetry++)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(QueuedRetryDelaySeconds), ct);
                        
                        response = await _httpClient.GetAsync(fullUrl, ct);
                        
                        if (response.StatusCode != System.Net.HttpStatusCode.Accepted)
                            break;
                        
                        Log.Debug("Report still queued, retry {Retry}/{MaxRetries}", queueRetry + 1, MaxQueuedRetries);
                    }

                    if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
                    {
                        result.Error = "Report still processing after max retries - try again later";
                        return result;
                    }
                }

                break;
            }

            if (response is null)
            {
                result.Error = "No response received";
                return result;
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                result.Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                result.ErrorDetails = errorContent;

                Log.Error("SUSHI error for special fetch {VendorName}: {Status} - {Error}",
                    vendor.Name, response.StatusCode, errorContent);

                return result;
            }

            // Success
            result.Success = true;
            result.JsonData = await response.Content.ReadAsStringAsync(ct);

            Log.Information("Successfully fetched special {ReportType} from {VendorName} ({Bytes} bytes)",
                reportType, vendor.Name, result.JsonData?.Length ?? 0);

            return result;
        }
        catch (HttpRequestException ex)
        {
            result.Error = $"Network error: {ex.Message}";
            Log.Error(ex, "Network error fetching special report from {VendorName}", vendor.Name);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            result.Error = "Request timed out";
            Log.Error("Timeout fetching special report from {VendorName}", vendor.Name);
        }
        catch (OperationCanceledException)
        {
            result.Error = "Request cancelled";
            result.Cancelled = true;
        }
        catch (Exception ex)
        {
            result.Error = $"Unexpected error: {ex.Message}";
            Log.Error(ex, "Error fetching special report from {VendorName}", vendor.Name);
        }

        return result;
    }

    private string BuildReportUrl(string baseUrl, string reportType)
    {
        var trimmedUrl = baseUrl.TrimEnd('/');
        
        if (trimmedUrl.EndsWith("/reports", StringComparison.OrdinalIgnoreCase))
        {
            return $"{trimmedUrl}/{reportType.ToLowerInvariant()}";
        }
        
        if (trimmedUrl.Contains("/r51"))
        {
            return $"{trimmedUrl}/reports/{reportType.ToLowerInvariant()}";
        }
        
        return $"{trimmedUrl}/r51/reports/{reportType.ToLowerInvariant()}";
    }

    private string BuildParameters(Vendor vendor, DateTime beginDate, DateTime endDate)
    {
        var beginDay = new DateTime(beginDate.Year, beginDate.Month, 1);
        var endDay = new DateTime(endDate.Year, endDate.Month, DateTime.DaysInMonth(endDate.Year, endDate.Month));
        
        var parameters = new Dictionary<string, string>
        {
            ["begin_date"] = beginDay.ToString("yyyy-MM-dd"),
            ["end_date"] = endDay.ToString("yyyy-MM-dd")
        };

        if (!string.IsNullOrEmpty(vendor.CustomerId))
            parameters["customer_id"] = vendor.CustomerId;

        if (!string.IsNullOrEmpty(vendor.RequestorId))
            parameters["requestor_id"] = vendor.RequestorId;

        if (!string.IsNullOrEmpty(vendor.ApiKey))
            parameters["api_key"] = vendor.ApiKey;

        if (!string.IsNullOrEmpty(vendor.Platform))
            parameters["platform"] = vendor.Platform;

        return string.Join("&", parameters.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
    }

    // Build parameters with custom filters for special reports
    private string BuildParametersWithCustom(Vendor vendor, DateTime beginDate, DateTime endDate, Dictionary<string, string> customParameters)
    {
        var beginDay = new DateTime(beginDate.Year, beginDate.Month, 1);
        var endDay = new DateTime(endDate.Year, endDate.Month, DateTime.DaysInMonth(endDate.Year, endDate.Month));
        
        var parameters = new Dictionary<string, string>
        {
            ["begin_date"] = beginDay.ToString("yyyy-MM-dd"),
            ["end_date"] = endDay.ToString("yyyy-MM-dd")
        };

        if (!string.IsNullOrEmpty(vendor.CustomerId))
            parameters["customer_id"] = vendor.CustomerId;

        if (!string.IsNullOrEmpty(vendor.RequestorId))
            parameters["requestor_id"] = vendor.RequestorId;

        if (!string.IsNullOrEmpty(vendor.ApiKey))
            parameters["api_key"] = vendor.ApiKey;

        if (!string.IsNullOrEmpty(vendor.Platform))
            parameters["platform"] = vendor.Platform;

        // Add custom parameters for special reports
        foreach (var kvp in customParameters)
        {
            parameters[kvp.Key] = kvp.Value;
        }

        return string.Join("&", parameters.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _httpClient.Dispose();
            _disposed = true;
        }
    }

    // Query a vendor's SUSHI API to get supported reports
    public async Task<SupportedReportsResult> GetSupportedReportsAsync(
        Vendor vendor,
        CancellationToken ct = default)
    {
        var result = new SupportedReportsResult
        {
            VendorName = vendor.Name
        };

        try
        {
            if (string.IsNullOrWhiteSpace(vendor.BaseUrl))
            {
                result.Error = "Vendor has no SUSHI URL configured";
                return result;
            }

            var sampleReportUrl = BuildReportUrl(vendor.BaseUrl, "pr");
            var reportsUrl = sampleReportUrl.Substring(0, sampleReportUrl.LastIndexOf('/'));

            var authParams = BuildAuthParameters(vendor);
            var fullUrl = string.IsNullOrEmpty(authParams) ? reportsUrl : $"{reportsUrl}?{authParams}";

            Log.Information("Testing connection to {VendorName}: {Url}", vendor.Name, fullUrl);

            HttpResponseMessage? response = null;
            int errorRetries = 0;
            
            // Retry loop for transient errors
            while (errorRetries <= MaxErrorRetries)
            {
                ct.ThrowIfCancellationRequested();
                response = await _httpClient.GetAsync(fullUrl, ct);

                if (response.StatusCode == (System.Net.HttpStatusCode)429)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = "Rate limited (429) - max retries exceeded";
                        return result;
                    }
                    var retryAfterSeconds = GetRetryAfterSeconds(response) ?? 
                        (BaseBackoffDelaySeconds * (int)Math.Pow(2, errorRetries - 1));
                    Log.Warning("Rate limited by {VendorName}. Waiting {Delay}s", vendor.Name, retryAfterSeconds);
                    await Task.Delay(TimeSpan.FromSeconds(retryAfterSeconds), ct);
                    continue;
                }

                if ((int)response.StatusCode >= 500)
                {
                    errorRetries++;
                    if (errorRetries > MaxErrorRetries)
                    {
                        result.Error = $"Server error ({(int)response.StatusCode}) - max retries exceeded";
                        return result;
                    }
                    var backoffDelay = BaseBackoffDelaySeconds * (int)Math.Pow(2, errorRetries - 1);
                    Log.Warning("Server error from {VendorName}. Waiting {Delay}s", vendor.Name, backoffDelay);
                    await Task.Delay(TimeSpan.FromSeconds(backoffDelay), ct);
                    continue;
                }
                break;
            }

            // Handle HTTP 202
            if (response!.StatusCode == System.Net.HttpStatusCode.Accepted)
            {
                Log.Information("Request queued by {VendorName}. Polling...", vendor.Name);
                for (int retry = 1; retry <= MaxQueuedRetries; retry++)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(TimeSpan.FromSeconds(QueuedRetryDelaySeconds), ct);
                    response = await _httpClient.GetAsync(fullUrl, ct);
                    if (response.StatusCode != System.Net.HttpStatusCode.Accepted)
                        break;
                }
                if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
                {
                    result.Error = "Request still queued after max retries";
                    return result;
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(ct);
                result.Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                result.ErrorDetails = errorContent;
                Log.Warning("Failed to get supported reports from {VendorName}: {Status}", 
                    vendor.Name, response.StatusCode);
                return result;
            }

            var content = await response.Content.ReadAsStringAsync(ct);
            result.SupportedReports = ParseSupportedReportsJson(content);
            result.Success = true;
            
            Log.Information("{VendorName} supports {Count} reports: {Reports}", 
                vendor.Name, result.SupportedReports.Count, string.Join(", ", result.SupportedReports));
            
            return result;
        }
        catch (TaskCanceledException)
        {
            result.Error = "Request timed out";
            return result;
        }
        catch (HttpRequestException ex)
        {
            result.Error = $"Connection failed: {ex.Message}";
            Log.Error(ex, "Connection failed to {VendorName}", vendor.Name);
            return result;
        }
        catch (Exception ex)
        {
            result.Error = $"Error: {ex.Message}";
            Log.Error(ex, "Failed to get supported reports from {VendorName}", vendor.Name);
            return result;
        }
    }

    // Build authentication parameters only (no date range) - for /reports endpoint
    private string BuildAuthParameters(Vendor vendor)
    {
        var parameters = new Dictionary<string, string>();

        if (!string.IsNullOrEmpty(vendor.CustomerId))
            parameters["customer_id"] = vendor.CustomerId;
        if (!string.IsNullOrEmpty(vendor.RequestorId))
            parameters["requestor_id"] = vendor.RequestorId;
        if (!string.IsNullOrEmpty(vendor.ApiKey))
            parameters["api_key"] = vendor.ApiKey;
        if (!string.IsNullOrEmpty(vendor.Platform))
            parameters["platform"] = vendor.Platform;

        return string.Join("&", parameters.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
    }

    // Parse the JSON response to extract supported report IDs
    private static List<string> ParseSupportedReportsJson(string jsonContent)
    {
        var supportedReports = new List<string>();
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(jsonContent);
            if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    string? reportId = null;
                    if (element.TryGetProperty("Report_ID", out var rid))
                        reportId = rid.GetString();
                    else if (element.TryGetProperty("report_id", out var ridLower))
                        reportId = ridLower.GetString();
                    else if (element.TryGetProperty("ReportID", out var ridCamel))
                        reportId = ridCamel.GetString();

                    if (!string.IsNullOrWhiteSpace(reportId))
                        supportedReports.Add(reportId.ToUpperInvariant());
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to parse supported reports JSON");
        }
        return supportedReports.Distinct().OrderBy(r => r).ToList();
    }
}

// Result of querying supported reports from a vendor
public class SupportedReportsResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? ErrorDetails { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public List<string> SupportedReports { get; set; } = new();
}

// Result of a SUSHI fetch operation
public class SushiResult
{
    public bool Success { get; set; }
    public bool Queued { get; set; }
    public bool Cancelled { get; set; }
    public string? Error { get; set; }
    public string? ErrorDetails { get; set; }
    public string? Message { get; set; }
    public string? JsonData { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string ReportType { get; set; } = string.Empty;
    public DateTime BeginDate { get; set; }
    public DateTime EndDate { get; set; }
}

