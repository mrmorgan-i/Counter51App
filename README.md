# COUNTER 5.1 Report Tool

A Windows desktop application for fetching, importing, managing, and visualizing COUNTER 5.1 usage statistics from library vendors via the SUSHI protocol.

## Overview

This tool automates the collection and analysis of COUNTER Release 5.1 usage reports from content providers. It supports all four master report types (Platform, Database, Title, and Item) and provides functionality for cost analysis, data visualization, and bulk report management.

Built as a modern replacement for the Python-based COUNTER 5 Report Tool, this application provides a native Windows experience with improved performance and a streamlined interface.

## Features

- **Vendor Management**: Configure multiple vendors with SUSHI credentials or mark as import-only (non-SUSHI)
- **SUSHI Fetch**: Retrieve master reports (PR, DR, TR, IR) directly from vendor APIs
- **Smart Fetching**: Skip months that already exist locally to avoid redundant downloads
- **Special Reports**: Fetch filtered reports with custom parameters (Data Type, Access Method, YOP ranges)
- **Report Import**: Import existing TSV report files into the database
- **Auto-Import**: Automatically import fetched reports into the database
- **Report Consolidation**: Merge reports from multiple vendors into single files per report type
- **Search and Filter**: Query imported data by vendor, date range, metric type, and title
- **Export**: Export search results to TSV or Excel formats
- **Visualization**: Generate bar and line charts grouped by month, vendor, or metric
- **Top N Analysis**: View the top N items by total usage
- **Cost Management**: Track subscription costs and calculate cost-per-use ratios
- **Retry Mechanisms**: Automatic retry with exponential backoff for rate-limited (429) and server error (5xx) responses

## File Structure

```
counter51-app/
├── Counter51App.sln              # Visual Studio solution
└── src/
    ├── Counter51.App/            # WinUI 3 desktop application
    │   ├── ViewModels/           # MVVM view models
    │   ├── Views/                # XAML pages
    │   └── Converters/           # Value converters
    ├── Counter51.Core/           # Domain models and interfaces
    │   ├── Models/               # Vendor, Report, Cost entities
    │   ├── Interfaces/           # Repository contracts
    │   └── Enums/                # Report types, metrics
    ├── Counter51.Infrastructure/ # Data access and external services
    │   ├── Data/                 # EF Core DbContext and repositories
    │   ├── Sushi/                # SUSHI API client and fetch service
    │   ├── Parsing/              # JSON-to-TSV and TSV parsing
    │   └── Import/               # Report import service
    └── Counter51.Tests/          # Unit tests (xUnit)
```

## Installation

### Requirements

- Windows 10 version 1809 or later
- .NET 8.0 SDK
- Visual Studio 2022 with the following workloads:
  - .NET Desktop Development
  - Windows App SDK (WinUI 3)

### Building from Source

1. Clone the repository
2. Open `counter51-app/Counter51App.sln` in Visual Studio 2022
3. Restore NuGet packages (automatic on build)
4. Select **x64** as the target platform
5. Build and run the `Counter51.App` project

### First Run

On first launch, the application creates:
- A SQLite database at `%LOCALAPPDATA%\Counter51App\counter51.db`
- A default reports directory at `Documents\Counter51Reports`
- A log file at `%LOCALAPPDATA%\Counter51App\logs\`

## SUSHI API Configuration

Each vendor requires specific SUSHI credentials. Configure these on the Vendors page:

| Field             | Description |
|-------------------|-------------|
| **Name**          | Display name for the vendor |
| **Base URL**      | SUSHI endpoint (e.g., `https://vendor.com/sushi/r51`) |
| **Customer ID**   | Your institution's customer identifier |
| **Requestor ID**  | Optional requestor identifier |
| **API Key**       | Optional API key for authentication |
| **Platform**      | Optional platform identifier |

The application automatically handles:
- Path normalization (appending `/r51/reports/` as needed)
- Date format variations (some vendors require `yyyy-MM-dd`)
- HTTP 202 queued responses with polling
- Rate limiting (429) with exponential backoff

### Vendor-Specific Notes

Some vendors have implementation quirks:
- **Elsevier**: Uses the `/r51/reports/` path convention
- **ProQuest**: Requires full date format (`yyyy-MM-dd`)
- **Some vendors**: Return 202 Accepted, requiring retry after delay

## Data Storage

### Database Schema

The application uses SQLite with Entity Framework Core. Tables include:

| Table | Description |
|-------|-------------|
| `vendors` | Vendor configurations and credentials |
| `pr_reports` | Platform Report data |
| `dr_reports` | Database Report data |
| `tr_reports` | Title Report data |
| `ir_reports` | Item Report data |
| `costs` | Subscription cost entries |
| `settings` | Application settings including schema version |

### Schema Versioning

The database schema version is tracked in the `settings` table. On startup:
1. The application validates the schema version
2. If a mismatch is detected, the existing database is backed up
3. A fresh database with the current schema is created

### File Output

Fetched reports are saved to the configured output directory with the structure:
```
{OutputDirectory}/
└── {Year}/
    └── {VendorName}/
        ├── {Vendor}_{ReportType}_{DateRange}.json
        └── {Vendor}_{ReportType}_{DateRange}.tsv
```

## Known Limitations

- **Windows Only**: WinUI 3 is Windows-specific; no cross-platform support
- **No COUNTER 4 Support**: This tool handles COUNTER 5.1 only
- **No Complex Query Builder**: The search uses a simplified filter approach rather than full AND/OR query construction
- **Single Database**: All data is stored in one SQLite file; no multi-user or server deployment

## Debugging

### Log Files

Logs are written to `%LOCALAPPDATA%\Counter51App\logs\counter51-.txt` with daily rotation.

Log levels:
- **Information**: Normal operations
- **Warning**: Non-fatal issues (e.g., validation warnings)
- **Error**: Failed operations with stack traces

### Common Issues

| Issue | Solution |
|-------|----------|
| Database locked error | Close any instances of DB Browser or the app before rebuilding |
| Vendor returns 403/401 | Verify SUSHI credentials are correct |
| Empty fetch results | Check vendor supports the requested report type |

### Running Tests

```bash
cd counter51-app
dotnet test src/Counter51.Tests/Counter51.Tests.csproj
```

## Credits

This application is a C# reimplementation inspired by the Python-based [COUNTER 5 Report Tool](https://github.com/CS-4820-Library-Project/COUNTER-5-Report-Tool-2020-5.0).

Developed by Kelly Lotsu-Morgan. Future iterations of this app will be built with the Tauri framework for cross-platform support.

### Technologies

- [WinUI 3](https://docs.microsoft.com/en-us/windows/apps/winui/winui3/) - Windows UI framework
- [CommunityToolkit.Mvvm](https://docs.microsoft.com/en-us/windows/communitytoolkit/mvvm/introduction) - MVVM framework
- [Entity Framework Core](https://docs.microsoft.com/en-us/ef/core/) - ORM for SQLite
- [Serilog](https://serilog.net/) - Structured logging
- [ClosedXML](https://closedxml.github.io/ClosedXML/) - Excel export

