using System;
using System.IO;
using System.Threading.Tasks;
using Counter51.Core.Interfaces;
using Counter51.Infrastructure.Data;
using Counter51.Infrastructure.Import;
using Counter51.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Serilog;

namespace Counter51.App;

/// <summary>
/// Application entry point
/// </summary>
public partial class App : Application
{
    private Window? _window;
    private IHost? _host;

    public static new App Current => (App)Application.Current;

    public IServiceProvider Services => (_host ?? throw new InvalidOperationException("Host not initialized")).Services;

    public Window? MainWindow => _window;

    public App()
    {
        InitializeComponent();

        ConfigureLogging();

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(ConfigureServices)
            .Build();

        UnhandledException += App_UnhandledException;
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.Exception, "Unhandled exception occurred");
        e.Handled = true;
    }

    private void ConfigureLogging()
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Counter51App", "logs", "counter51-.log");

        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7)
            .WriteTo.Debug()
            .CreateLogger();

        Log.Information("Counter51 application starting...");
    }

    private void ConfigureServices(IServiceCollection services)
    {
        // Database
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Counter51App", "counter51.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

        services.AddDbContext<Counter51DbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        // Repositories
        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<IPlatformReportRepository, PlatformReportRepository>();
        services.AddScoped<IDatabaseReportRepository, DatabaseReportRepository>();
        services.AddScoped<ITitleReportRepository, TitleReportRepository>();
        services.AddScoped<IItemReportRepository, ItemReportRepository>();
        services.AddScoped<ICostRepository, CostRepository>();
        services.AddScoped<ISettingsService, SettingsService>();

        // Services
        services.AddScoped<ImportService>();
        services.AddScoped<IReportQueryService, ReportQueryService>();

        // ViewModels
        services.AddTransient<ViewModels.VendorsViewModel>();
        services.AddTransient<ViewModels.FetchViewModel>();
        services.AddTransient<ViewModels.FetchSpecialViewModel>();
        services.AddTransient<ViewModels.ImportViewModel>();
        services.AddTransient<ViewModels.SearchViewModel>();
        services.AddTransient<ViewModels.CostsViewModel>();
        services.AddTransient<ViewModels.VisualViewModel>();
        services.AddTransient<ViewModels.SettingsViewModel>();

        // Logging
        services.AddLogging(builder => builder.AddSerilog(dispose: true));
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            await InitializeDatabaseAsync();

            _window = new MainWindow();
            
            // Apply saved theme
            await ApplySavedThemeAsync();
            
            _window.Activate();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Failed to launch application");
            throw;
        }
    }

    private async Task ApplySavedThemeAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            var settings = await settingsService.LoadAsync();
            
            if (_window?.Content is not FrameworkElement rootElement) return;

            var theme = settings.Theme ?? "System";
            var requestedTheme = theme switch
            {
                "Dark" => ElementTheme.Dark,
                "Light" => ElementTheme.Light,
                _ => ElementTheme.Default
            };

            rootElement.RequestedTheme = requestedTheme;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to apply saved theme");
        }
    }

    private async Task InitializeDatabaseAsync()
    {
        try
        {
            var dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Counter51App", "counter51.db");

            using var scope = Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<Counter51DbContext>();

            var initializer = new DatabaseInitializer(context, dbPath);
            var result = await initializer.InitializeAsync();

            if (!result.Success)
            {
                Log.Error("Database initialization failed: {Error}", result.Error);
                throw new InvalidOperationException($"Database initialization failed: {result.Error}");
            }

            if (result.CreatedNew)
            {
                Log.Information("Created new database");
            }
            else if (result.Rebuilt)
            {
                Log.Warning("Database was rebuilt due to schema mismatch. Backup saved to: {Backup}", 
                    result.BackupPath);
            }

            Log.Information("Database initialized successfully (schema v{Version})", 
                DatabaseInitializer.CurrentSchemaVersion);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error initializing database");
            throw;
        }
    }
}
