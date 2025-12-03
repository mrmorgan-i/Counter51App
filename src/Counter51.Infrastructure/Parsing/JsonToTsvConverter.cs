using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Serilog;

namespace Counter51.Infrastructure.Parsing;

/// <summary>
/// Converts COUNTER 5.1 JSON reports to TSV format.
/// </summary>
public class JsonToTsvConverter
{
    public async Task<ConversionResult> ConvertAndSaveAsync(
        string jsonData,
        string outputPath,
        string vendorName)
    {
        var result = new ConversionResult { OutputPath = outputPath };

        try
        {
            using var doc = JsonDocument.Parse(jsonData);
            var root = doc.RootElement;

            // Parse header
            var header = root.GetProperty("Report_Header");
            var reportId = header.TryGetProperty("Report_ID", out var rid) ? rid.GetString() ?? "" : "";
            var reportName = header.TryGetProperty("Report_Name", out var rn) ? rn.GetString() ?? "" : "";
            var release = header.TryGetProperty("Release", out var rel) ? rel.GetString() ?? "5.1" : "5.1";
            var institutionName = header.TryGetProperty("Institution_Name", out var inst) ? inst.GetString() ?? "" : "";
            var created = header.TryGetProperty("Created", out var cr) ? cr.GetString() ?? "" : "";
            var createdBy = header.TryGetProperty("Created_By", out var cb) ? cb.GetString() ?? "" : "";
            var registryRecord = header.TryGetProperty("Registry_Record", out var rr) ? rr.GetString() ?? "" : "";

            // Extract header metadata
            var metricTypes = ExtractSemicolonDelimitedString(header, "Metric_Types");
            var reportFilters = ExtractSemicolonDelimitedString(header, "Report_Filters");
            var reportAttributes = ExtractSemicolonDelimitedString(header, "Report_Attributes");
            var exceptions = ExtractExceptions(header);
            var reportingPeriod = ExtractReportingPeriod(header);

            result.ReportType = reportId;
            result.RecordCount = 0;

            // First pass: Collect all unique months and Item_ID types from report items
            var actualMonths = new HashSet<string>();
            var discoveredItemIdTypes = new List<string>();
            
            if (root.TryGetProperty("Report_Items", out var reportItems) && reportItems.ValueKind == JsonValueKind.Array)
            {
                CollectMonthsAndItemIdTypes(reportItems, actualMonths, discoveredItemIdTypes);
            }

            // Sort months chronologically
            var monthColumns = actualMonths
                .Select(m => {
                    if (DateTime.TryParse(m + "-01", out var dt))
                        return (Month: m, Date: dt);
                    return (Month: m, Date: DateTime.MaxValue);
                })
                .OrderBy(x => x.Date)
                .Select(x => x.Date.ToString("MMM-yyyy", CultureInfo.InvariantCulture))
                .ToList();

            // Use requested range if no actual data found
            if (monthColumns.Count == 0)
            {
                var (requestedBegin, requestedEnd) = ParseDateRange(header);
                monthColumns = GetMonthColumns(requestedBegin, requestedEnd);
                Log.Warning("No actual months found in data, using requested range");
            }

            var sb = new StringBuilder();

            // Write TSV header rows
            sb.AppendLine($"Report_Name\t{reportName}");
            sb.AppendLine($"Report_ID\t{reportId}");
            sb.AppendLine($"Release\t{release}");
            sb.AppendLine($"Institution_Name\t{institutionName}");
            sb.AppendLine($"Institution_ID\t{GetInstitutionId(header)}");
            sb.AppendLine($"Metric_Types\t{metricTypes}");
            sb.AppendLine($"Report_Filters\t{reportFilters}");
            sb.AppendLine($"Report_Attributes\t{reportAttributes}");
            sb.AppendLine($"Exceptions\t{exceptions}");
            sb.AppendLine($"Reporting_Period\t{reportingPeriod}");
            sb.AppendLine($"Created\t{created}");
            sb.AppendLine($"Created_By\t{createdBy}");
            if (release == "5.1")
                sb.AppendLine($"Registry_Record\t{registryRecord}");
            sb.AppendLine();

            // Build column headers
            var columnHeaders = BuildColumnHeaders(reportId, discoveredItemIdTypes, monthColumns);
            sb.AppendLine(string.Join("\t", columnHeaders));

            // Parse and convert report items
            if (root.TryGetProperty("Report_Items", out reportItems) && reportItems.ValueKind == JsonValueKind.Array)
            {
                foreach (var reportItem in reportItems.EnumerateArray())
                {
                    // Handle IR nested structure: Report_Items[].Items[]
                    if (reportItem.TryGetProperty("Items", out var nestedItems) && nestedItems.ValueKind == JsonValueKind.Array)
                    {
                        var parentInfo = ExtractParentInfo(reportItem);
                        
                        foreach (var item in nestedItems.EnumerateArray())
                        {
                            var rows = ConvertItemToRows(item, reportId, discoveredItemIdTypes, monthColumns, parentInfo);
                            foreach (var row in rows)
                            {
                                sb.AppendLine(row);
                                result.RecordCount++;
                            }
                        }
                    }
                    else
                    {
                        var rows = ConvertItemToRows(reportItem, reportId, discoveredItemIdTypes, monthColumns, null);
                        foreach (var row in rows)
                        {
                            sb.AppendLine(row);
                            result.RecordCount++;
                        }
                    }
                }
            }

            // Save file with UTF-8 no BOM for Excel compatibility
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            await File.WriteAllTextAsync(outputPath, sb.ToString(), utf8NoBom);

            result.Success = true;
            Log.Information("Converted {ReportType} to TSV: {Path} ({Records} records, {Months} months, {IdTypes} ID types)",
                reportId, outputPath, result.RecordCount, monthColumns.Count, discoveredItemIdTypes.Count);
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            Log.Error(ex, "Failed to convert JSON to TSV");
        }

        return result;
    }

    private void CollectMonthsAndItemIdTypes(JsonElement reportItems, HashSet<string> months, List<string> itemIdTypes)
    {
        foreach (var item in reportItems.EnumerateArray())
        {
            // Check nested Items for IR reports
            if (item.TryGetProperty("Items", out var nestedItems) && nestedItems.ValueKind == JsonValueKind.Array)
            {
                // Collect from parent item too
                CollectItemIdTypes(item, itemIdTypes);
                CollectMonthsAndItemIdTypes(nestedItems, months, itemIdTypes);
                continue;
            }

            // Collect Item_ID types from this item
            CollectItemIdTypes(item, itemIdTypes);

            if (item.TryGetProperty("Attribute_Performance", out var attrPerf) && attrPerf.ValueKind == JsonValueKind.Array)
            {
                foreach (var ap in attrPerf.EnumerateArray())
                {
                    if (ap.TryGetProperty("Performance", out var perf) && perf.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var metricProp in perf.EnumerateObject())
                        {
                            if (metricProp.Value.ValueKind == JsonValueKind.Object)
                            {
                                foreach (var monthProp in metricProp.Value.EnumerateObject())
                                {
                                    months.Add(monthProp.Name);
                                }
                            }
                        }
                    }
                }
            }

            // COUNTER 5.0 format: Performance[].Period.Begin_Date
            if (item.TryGetProperty("Performance", out var perf50) && perf50.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in perf50.EnumerateArray())
                {
                    if (p.TryGetProperty("Period", out var period))
                    {
                        if (period.TryGetProperty("Begin_Date", out var bd))
                        {
                            var dateStr = bd.GetString();
                            if (DateTime.TryParse(dateStr, out var dt))
                            {
                                months.Add(dt.ToString("yyyy-MM"));
                            }
                        }
                    }
                }
            }
        }
    }

    // Collect unique Item_ID types
    private void CollectItemIdTypes(JsonElement item, List<string> itemIdTypes)
    {
        if (!item.TryGetProperty("Item_ID", out var itemId))
            return;

        // 5.0 format: Array of {Type, Value}
        if (itemId.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in itemId.EnumerateArray())
            {
                if (id.TryGetProperty("Type", out var t))
                {
                    var idType = t.GetString();
                    if (!string.IsNullOrEmpty(idType))
                    {
                        var normalizedType = NormalizeItemIdType(idType);
                        if (!itemIdTypes.Contains(normalizedType))
                            itemIdTypes.Add(normalizedType);
                    }
                }
            }
        }
        // 5.1 format: Object with Type as key
        else if (itemId.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in itemId.EnumerateObject())
            {
                var normalizedType = NormalizeItemIdType(prop.Name);
                if (!itemIdTypes.Contains(normalizedType))
                    itemIdTypes.Add(normalizedType);
            }
        }
    }

    // Build column headers dynamically
    private List<string> BuildColumnHeaders(string reportType, List<string> itemIdTypes, List<string> monthColumns)
    {
        var headers = new List<string>();

        // Get base report type
        var baseType = GetBaseReportType(reportType);

        // Base headers per report type (before Item_ID columns)
        var baseHeaders = baseType switch
        {
            "PR" => new[] { "Platform" },
            "DR" => new[] { "Database", "Publisher", "Publisher_ID", "Platform" },
            "TR" => new[] { "Title", "Publisher", "Publisher_ID", "Platform" },
            "IR" => new[] { "Item", "Publisher", "Publisher_ID", "Platform" },
            _ => new[] { "Title" }
        };
        headers.AddRange(baseHeaders);

        // Dynamic Item_ID type columns
        if (itemIdTypes.Count > 0)
        {
            headers.AddRange(itemIdTypes);
        }

        var suffixHeaders = GetSuffixHeaders(reportType, baseType);
        headers.AddRange(suffixHeaders);

        // Month columns
        headers.AddRange(monthColumns);

        return headers;
    }

    // Extract base report type from standard view IDs
    private static string GetBaseReportType(string reportType)
    {
        if (string.IsNullOrEmpty(reportType)) return "TR";
        
        if (reportType.Contains('_'))
        {
            var prefix = reportType.Split('_')[0];
            if (prefix is "PR" or "DR" or "TR" or "IR")
                return prefix;
        }
        
        return reportType;
    }

    // Get suffix headers based on report type
    private static string[] GetSuffixHeaders(string reportType, string baseType)
    {
        return reportType switch
        {
            // PR Standard Views
            "PR_P1" => new[] { "Metric_Type", "Reporting_Period_Total" },
            
            // DR Standard Views
            "DR_D1" => new[] { "Metric_Type", "Reporting_Period_Total" },
            "DR_D2" => new[] { "Metric_Type", "Reporting_Period_Total" },
            
            // TR Standard Views (Journal)
            "TR_J1" => new[] { "Metric_Type", "Reporting_Period_Total" },
            "TR_J2" => new[] { "Metric_Type", "Reporting_Period_Total" },
            "TR_J3" => new[] { "Access_Type", "Metric_Type", "Reporting_Period_Total" },
            "TR_J4" => new[] { "YOP", "Metric_Type", "Reporting_Period_Total" },
            
            // TR Standard Views (Book)
            "TR_B1" => new[] { "YOP", "Metric_Type", "Reporting_Period_Total" },
            "TR_B2" => new[] { "YOP", "Metric_Type", "Reporting_Period_Total" },
            "TR_B3" => new[] { "Access_Type", "Metric_Type", "Reporting_Period_Total" },
            
            // IR Standard Views
            "IR_A1" => new[] { "Parent_Title", "Parent_DOI", "Parent_Proprietary_ID",
                              "Access_Type", "Metric_Type", "Reporting_Period_Total" },
            "IR_M1" => new[] { "Metric_Type", "Reporting_Period_Total" },
            
            // Master reports use full suffix headers
            _ => baseType switch
            {
                "PR" => new[] { "Data_Type", "Access_Method", "Metric_Type", "Reporting_Period_Total" },
                "DR" => new[] { "Data_Type", "Access_Method", "Metric_Type", "Reporting_Period_Total" },
                "TR" => new[] { "Data_Type", "Section_Type", "YOP", "Access_Type", "Access_Method", "Metric_Type", "Reporting_Period_Total" },
                "IR" => new[] { "Parent_Title", "Parent_Authors", "Parent_Publication_Date", "Parent_Article_Version",
                              "Parent_Data_Type", "Parent_DOI", "Parent_Proprietary_ID", "Parent_ISBN", 
                              "Parent_Print_ISSN", "Parent_Online_ISSN", "Parent_URI",
                              "Authors", "Publication_Date", "Article_Version",
                              "Data_Type", "YOP", "Access_Type", "Access_Method", "Metric_Type", "Reporting_Period_Total" },
                _ => new[] { "Metric_Type", "Reporting_Period_Total" }
            }
        };
    }

    // Convert a report item to TSV rows
    private List<string> ConvertItemToRows(JsonElement item, string reportType, List<string> itemIdTypes, 
        List<string> monthColumns, Dictionary<string, string>? parentInfo)
    {
        var rows = new List<string>();

        // Extract item properties
        var title = GetStringProp(item, "Title", "Item", "Database", "Platform");
        var publisher = GetStringProp(item, "Publisher");
        var publisherIds = FormatPublisherId(item);
        var platform = GetStringProp(item, "Platform");
        var itemIds = ParseAllItemIds(item);
        
        // IR-specific fields
        var authors = GetStringProp(item, "Authors");
        var publicationDate = GetStringProp(item, "Publication_Date");
        var articleVersion = GetStringProp(item, "Article_Version");

        // Handle COUNTER 5.1 format (Attribute_Performance)
        if (item.TryGetProperty("Attribute_Performance", out var attrPerf) && attrPerf.ValueKind == JsonValueKind.Array)
        {
            foreach (var ap in attrPerf.EnumerateArray())
            {
                var dataType = GetStringProp(ap, "Data_Type");
                var accessType = GetStringProp(ap, "Access_Type");
                var accessMethod = GetStringProp(ap, "Access_Method");
                var yop = GetStringProp(ap, "YOP");
                var sectionType = GetStringProp(ap, "Section_Type");

                if (ap.TryGetProperty("Performance", out var perfObj) && perfObj.ValueKind == JsonValueKind.Object)
                {
                    foreach (var metricProp in perfObj.EnumerateObject())
                    {
                        var metricType = metricProp.Name;
                        var monthData = new Dictionary<string, int>();

                        if (metricProp.Value.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var monthProp in metricProp.Value.EnumerateObject())
                            {
                                var monthStr = monthProp.Name;
                                if (DateTime.TryParse(monthStr + "-01", out var dt))
                                {
                                    var monthKey = dt.ToString("MMM-yyyy", CultureInfo.InvariantCulture);
                                    monthData[monthKey] = monthProp.Value.GetInt32();
                                }
                            }
                        }

                        var row = BuildRow(reportType, title, publisher, publisherIds, platform, 
                            itemIds, itemIdTypes, dataType, sectionType, yop, accessType, accessMethod, 
                            metricType, monthColumns, monthData, parentInfo, authors, publicationDate, articleVersion);
                        rows.Add(row);
                    }
                }
            }
        }
        // Handle COUNTER 5.0 format (Performance array)
        else if (item.TryGetProperty("Performance", out var perf50) && perf50.ValueKind == JsonValueKind.Array)
        {
            var metricCounts = new Dictionary<string, Dictionary<string, int>>();

            foreach (var performance in perf50.EnumerateArray())
            {
                var period = performance.TryGetProperty("Period", out var p) ? p : default;
                var beginDate = period.TryGetProperty("Begin_Date", out var bd) ? bd.GetString() : "";

                string monthKey = "";
                if (DateTime.TryParse(beginDate, out var dt))
                    monthKey = dt.ToString("MMM-yyyy", CultureInfo.InvariantCulture);

                if (performance.TryGetProperty("Instance", out var instances) && instances.ValueKind == JsonValueKind.Array)
                {
                    foreach (var instance in instances.EnumerateArray())
                    {
                        var metricType = instance.TryGetProperty("Metric_Type", out var mt) ? mt.GetString() ?? "" : "";
                        var count = instance.TryGetProperty("Count", out var c) ? c.GetInt32() : 0;

                        if (!metricCounts.ContainsKey(metricType))
                            metricCounts[metricType] = new Dictionary<string, int>();

                        if (!string.IsNullOrEmpty(monthKey))
                            metricCounts[metricType][monthKey] = count;
                    }
                }
            }

            foreach (var (metricType, monthData) in metricCounts)
            {
                var row = BuildRow(reportType, title, publisher, publisherIds, platform, 
                    itemIds, itemIdTypes, "", "", "", "", "", metricType, monthColumns, monthData, 
                    parentInfo, authors, publicationDate, articleVersion);
                rows.Add(row);
            }
        }

        return rows;
    }

    // Build a TSV row with dynamic Item_ID columns
    private string BuildRow(string reportType, string title, string publisher, string publisherIds,
        string platform, Dictionary<string, string> itemIds, List<string> itemIdTypes,
        string dataType, string sectionType, string yop, string accessType, string accessMethod, 
        string metricType, List<string> monthColumns, Dictionary<string, int> monthData, 
        Dictionary<string, string>? parentInfo,
        string authors = "", string publicationDate = "", string articleVersion = "")
    {
        var values = new List<string>();
        var total = monthData.Values.Sum();
        var baseType = GetBaseReportType(reportType);

        // Base columns per report type
        switch (baseType)
        {
            case "PR":
                values.Add(platform);
                break;
            case "DR":
                values.AddRange(new[] { title, publisher, publisherIds, platform });
                break;
            case "TR":
                values.AddRange(new[] { title, publisher, publisherIds, platform });
                break;
            case "IR":
                values.AddRange(new[] { title, publisher, publisherIds, platform });
                break;
            default:
                values.Add(title);
                break;
        }

        // Dynamic Item_ID columns
        foreach (var idType in itemIdTypes)
        {
            values.Add(itemIds.GetValueOrDefault(idType, ""));
        }

        // Suffix columns
        var suffixValues = BuildSuffixValues(reportType, baseType, dataType, sectionType, yop, 
            accessType, accessMethod, metricType, total, parentInfo, authors, publicationDate, articleVersion);
        values.AddRange(suffixValues);

        // Month columns
        foreach (var month in monthColumns)
        {
            values.Add(monthData.TryGetValue(month, out var count) ? count.ToString() : "0");
        }

        return string.Join("\t", values);
    }

    // Build suffix values based on report type
    private static List<string> BuildSuffixValues(string reportType, string baseType,
        string dataType, string sectionType, string yop, string accessType, string accessMethod,
        string metricType, int total, Dictionary<string, string>? parentInfo,
        string authors, string publicationDate, string articleVersion)
    {
        var values = new List<string>();
        var totalStr = total.ToString();

        // Standard views have specific column subsets
        switch (reportType)
        {
            // PR Standard Views
            case "PR_P1":
                values.AddRange(new[] { metricType, totalStr });
                break;
            
            // DR Standard Views
            case "DR_D1":
            case "DR_D2":
                values.AddRange(new[] { metricType, totalStr });
                break;
            
            // TR Standard Views (Journal)
            case "TR_J1":
            case "TR_J2":
                values.AddRange(new[] { metricType, totalStr });
                break;
            case "TR_J3":
                values.AddRange(new[] { accessType, metricType, totalStr });
                break;
            case "TR_J4":
                values.AddRange(new[] { yop, metricType, totalStr });
                break;
            
            // TR Standard Views (Book)
            case "TR_B1":
            case "TR_B2":
                values.AddRange(new[] { yop, metricType, totalStr });
                break;
            case "TR_B3":
                values.AddRange(new[] { accessType, metricType, totalStr });
                break;
            
            // IR Standard Views
            case "IR_A1":
                values.AddRange(new[] {
                    parentInfo?.GetValueOrDefault("Parent_Title", "") ?? "",
                    parentInfo?.GetValueOrDefault("Parent_DOI", "") ?? "",
                    parentInfo?.GetValueOrDefault("Parent_Proprietary_ID", "") ?? "",
                    accessType, metricType, totalStr
                });
                break;
            case "IR_M1":
                values.AddRange(new[] { metricType, totalStr });
                break;
            
            // Master reports - full columns
            default:
                switch (baseType)
                {
                    case "PR":
                        values.AddRange(new[] { dataType, accessMethod, metricType, totalStr });
                        break;
                    case "DR":
                        values.AddRange(new[] { dataType, accessMethod, metricType, totalStr });
                        break;
                    case "TR":
                        values.AddRange(new[] { dataType, sectionType, yop, accessType, accessMethod, metricType, totalStr });
                        break;
                    case "IR":
                        values.AddRange(new[] {
                            parentInfo?.GetValueOrDefault("Parent_Title", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Authors", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Publication_Date", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Article_Version", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Data_Type", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_DOI", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Proprietary_ID", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_ISBN", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Print_ISSN", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_Online_ISSN", "") ?? "",
                            parentInfo?.GetValueOrDefault("Parent_URI", "") ?? "",
                            authors,
                            publicationDate,
                            articleVersion,
                            dataType, yop, accessType, accessMethod, metricType, totalStr
                        });
                        break;
                    default:
                        values.AddRange(new[] { metricType, totalStr });
                        break;
                }
                break;
        }

        return values;
    }

    // Parse all Item IDs from an item
    private Dictionary<string, string> ParseAllItemIds(JsonElement item)
    {
        var ids = new Dictionary<string, string>();

        if (!item.TryGetProperty("Item_ID", out var itemId))
            return ids;

        // 5.0 format: Array of {Type, Value}
        if (itemId.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in itemId.EnumerateArray())
            {
                var type = id.TryGetProperty("Type", out var t) ? t.GetString() ?? "" : "";
                var value = id.TryGetProperty("Value", out var v) ? v.GetString() ?? "" : "";
                if (!string.IsNullOrEmpty(type) && !string.IsNullOrEmpty(value))
                {
                    if (ids.ContainsKey(type))
                        ids[type] = ids[type] + "; " + value;
                    else
                        ids[type] = value;
                }
            }
        }
        // 5.1 format
        else if (itemId.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in itemId.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    ids[prop.Name] = prop.Value.GetString() ?? "";
                }
                else if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    var vals = new List<string>();
                    foreach (var v in prop.Value.EnumerateArray())
                        vals.Add(v.GetString() ?? "");
                    ids[prop.Name] = string.Join("; ", vals);
                }
            }
        }

        // Normalize keys to match COUNTER spec column names
        var normalizedIds = new Dictionary<string, string>();
        foreach (var (key, value) in ids)
        {
            normalizedIds[NormalizeItemIdType(key)] = value;
        }
        return normalizedIds;
    }

    // Normalize Item_ID type names to match COUNTER spec column headers
    private static string NormalizeItemIdType(string jsonKey)
    {
        return jsonKey switch
        {
            "Proprietary" => "Proprietary_ID",
            _ => jsonKey
        };
    }

    private string FormatPublisherId(JsonElement item)
    {
        if (!item.TryGetProperty("Publisher_ID", out var pubId))
            return "";

        var ids = new List<string>();

        // 5.0 format: Array of {Type, Value}
        if (pubId.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in pubId.EnumerateArray())
            {
                var type = id.TryGetProperty("Type", out var t) ? t.GetString() : "";
                var value = id.TryGetProperty("Value", out var v) ? v.GetString() : "";
                if (!string.IsNullOrEmpty(value))
                    ids.Add(string.IsNullOrEmpty(type) ? value : $"{type}:{value}");
            }
        }
        // 5.1 format: Object { "ISNI": ["value1", "value2"] }
        else if (pubId.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in pubId.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var v in prop.Value.EnumerateArray())
                        ids.Add($"{prop.Name}:{v.GetString()}");
                }
                else if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    ids.Add($"{prop.Name}:{prop.Value.GetString()}");
                }
            }
        }

        return string.Join("; ", ids);
    }

    // Extract parent info for IR reports
    private Dictionary<string, string>? ExtractParentInfo(JsonElement reportItem)
    {
        var parent = new Dictionary<string, string>();
        
        // Basic parent info
        if (reportItem.TryGetProperty("Title", out var title))
            parent["Parent_Title"] = title.GetString() ?? "";
        if (reportItem.TryGetProperty("Publisher", out var pub))
            parent["Parent_Publisher"] = pub.GetString() ?? "";
        if (reportItem.TryGetProperty("Platform", out var plat))
            parent["Parent_Platform"] = plat.GetString() ?? "";
        
        // COUNTER 5.1 additional parent fields
        if (reportItem.TryGetProperty("Authors", out var authors))
            parent["Parent_Authors"] = authors.GetString() ?? "";
        if (reportItem.TryGetProperty("Publication_Date", out var pubDate))
            parent["Parent_Publication_Date"] = pubDate.GetString() ?? "";
        if (reportItem.TryGetProperty("Article_Version", out var artVer))
            parent["Parent_Article_Version"] = artVer.GetString() ?? "";
        if (reportItem.TryGetProperty("Data_Type", out var dataType))
            parent["Parent_Data_Type"] = dataType.GetString() ?? "";
        
        // Parent Item_ID
        var ids = ParseAllItemIds(reportItem);
        if (ids.TryGetValue("DOI", out var doi)) parent["Parent_DOI"] = doi;
        if (ids.TryGetValue("Proprietary", out var prop)) parent["Parent_Proprietary_ID"] = prop;
        if (ids.TryGetValue("Proprietary_ID", out var propId)) parent["Parent_Proprietary_ID"] = propId;
        if (ids.TryGetValue("ISBN", out var isbn)) parent["Parent_ISBN"] = isbn;
        if (ids.TryGetValue("Print_ISSN", out var pissn)) parent["Parent_Print_ISSN"] = pissn;
        if (ids.TryGetValue("Online_ISSN", out var oissn)) parent["Parent_Online_ISSN"] = oissn;
        if (ids.TryGetValue("URI", out var uri)) parent["Parent_URI"] = uri;

        return parent.Count > 0 ? parent : null;
    }

    private string GetInstitutionId(JsonElement header)
    {
        if (!header.TryGetProperty("Institution_ID", out var instId))
            return "";

        var ids = new List<string>();

        // 5.0 format: Array
        if (instId.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in instId.EnumerateArray())
            {
                var type = id.TryGetProperty("Type", out var t) ? t.GetString() : "";
                var value = id.TryGetProperty("Value", out var v) ? v.GetString() : "";
                if (!string.IsNullOrEmpty(type) && !string.IsNullOrEmpty(value))
                    ids.Add($"{type}:{value}");
            }
        }
        // 5.1 format: Object { "ISNI": "value" }
        else if (instId.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in instId.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var val in prop.Value.EnumerateArray())
                        ids.Add($"{prop.Name}:{val.GetString()}");
                }
                else
                {
                    ids.Add($"{prop.Name}:{prop.Value.GetString()}");
                }
            }
        }

        return string.Join("; ", ids);
    }

    private string ExtractSemicolonDelimitedString(JsonElement header, string propertyName)
    {
        if (!header.TryGetProperty(propertyName, out var prop))
            return "";

        var values = new List<string>();

        // 5.0 format: Array of {Name, Value}
        if (prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                var name = item.TryGetProperty("Name", out var n) ? n.GetString() : "";
                
                var value = "";
                if (item.TryGetProperty("Value", out var v))
                {
                    if (v.ValueKind == JsonValueKind.Array)
                        value = string.Join("|", v.EnumerateArray().Select(x => x.GetString()));
                    else
                        value = v.GetString() ?? "";
                }

                if (!string.IsNullOrEmpty(name))
                {
                    if (propertyName == "Report_Filters" && (name == "Begin_Date" || name == "End_Date"))
                        continue;
                    values.Add($"{name}={value}");
                }
            }
        }
        // 5.1 format: Object
        else if (prop.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in prop.EnumerateObject())
            {
                if (propertyName == "Report_Filters" && (p.Name == "Begin_Date" || p.Name == "End_Date"))
                    continue;

                var value = p.Value.ValueKind == JsonValueKind.Array
                    ? string.Join("|", p.Value.EnumerateArray().Select(v => v.GetString()))
                    : p.Value.GetString() ?? "";
                values.Add($"{p.Name}={value}");
            }
        }

        return string.Join("; ", values);
    }

    // Extract Reporting_Period from header (Begin_Date and End_Date)
    private string ExtractReportingPeriod(JsonElement header)
    {
        var (begin, end) = ParseDateRange(header);
        return $"Begin_Date={begin:yyyy-MM-dd}; End_Date={end:yyyy-MM-dd}";
    }

    // Extract Exceptions from header
    private string ExtractExceptions(JsonElement header)
    {
        if (!header.TryGetProperty("Exceptions", out var exc))
            return "";

        var exceptions = new List<string>();

        if (exc.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in exc.EnumerateArray())
            {
                var code = e.TryGetProperty("Code", out var c) ? c.ToString() : "";
                var msg = e.TryGetProperty("Message", out var m) ? m.GetString() : "";
                var data = e.TryGetProperty("Data", out var d) ? d.GetString() : "";
                
                var exStr = $"{code}={msg}";
                if (!string.IsNullOrEmpty(data))
                    exStr += $"({data})";
                
                if (!string.IsNullOrEmpty(code))
                    exceptions.Add(exStr);
            }
        }

        return string.Join("; ", exceptions);
    }

    // Parse date range from Report_Filters
    private (DateTime begin, DateTime end) ParseDateRange(JsonElement header)
    {
        DateTime begin = DateTime.Now.AddMonths(-1);
        DateTime end = DateTime.Now;

        if (header.TryGetProperty("Report_Filters", out var filters))
        {
            // 5.0 format: Array
            if (filters.ValueKind == JsonValueKind.Array)
            {
                foreach (var filter in filters.EnumerateArray())
                {
                    var name = filter.TryGetProperty("Name", out var n) ? n.GetString() : "";
                    var value = filter.TryGetProperty("Value", out var v) ? v.GetString() : "";
                    
                    if (name == "Begin_Date" && DateTime.TryParse(value, out var b))
                        begin = b;
                    if (name == "End_Date" && DateTime.TryParse(value, out var e))
                        end = e;
                }
            }
            // 5.1 format: Object
            else if (filters.ValueKind == JsonValueKind.Object)
            {
                if (filters.TryGetProperty("Begin_Date", out var bd) && DateTime.TryParse(bd.GetString(), out var b))
                    begin = b;
                if (filters.TryGetProperty("End_Date", out var ed) && DateTime.TryParse(ed.GetString(), out var e))
                    end = e;
            }
        }

        return (begin, end);
    }

    // Generate month columns for a date range
    private List<string> GetMonthColumns(DateTime begin, DateTime end)
    {
        var columns = new List<string>();
        var current = new DateTime(begin.Year, begin.Month, 1);
        var endMonth = new DateTime(end.Year, end.Month, 1);

        while (current <= endMonth)
        {
            columns.Add(current.ToString("MMM-yyyy", CultureInfo.InvariantCulture));
            current = current.AddMonths(1);
        }

        return columns;
    }

    // Get string property, trying multiple property names
    private string GetStringProp(JsonElement elem, params string[] propNames)
    {
        foreach (var name in propNames)
        {
            if (elem.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString() ?? "";
        }
        return "";
    }
}

public class ConversionResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string OutputPath { get; set; } = "";
    public string ReportType { get; set; } = "";
    public int RecordCount { get; set; }
}

