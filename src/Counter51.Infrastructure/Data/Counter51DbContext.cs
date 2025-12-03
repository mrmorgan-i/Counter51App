using Counter51.Core.Models;
using Counter51.Core.Models.Reports;
using Counter51.Core.Models.Reports.StandardViews;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// Entity Framework Core database context for COUNTER 5.1 data
/// </summary>
public class Counter51DbContext : DbContext
{
    public Counter51DbContext(DbContextOptions<Counter51DbContext> options) : base(options)
    {
    }

    // Master Reports
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<PlatformReport> PlatformReports => Set<PlatformReport>();
    public DbSet<DatabaseReport> DatabaseReports => Set<DatabaseReport>();
    public DbSet<TitleReport> TitleReports => Set<TitleReport>();
    public DbSet<ItemReport> ItemReports => Set<ItemReport>();
    public DbSet<CostEntry> Costs => Set<CostEntry>();
    public DbSet<Setting> Settings => Set<Setting>();

    // Standard Views - Platform
    public DbSet<PlatformUsage> PlatformUsageReports => Set<PlatformUsage>();

    // Standard Views - Database
    public DbSet<DatabaseSearchUsage> DatabaseSearchUsageReports => Set<DatabaseSearchUsage>();
    public DbSet<DatabaseAccessDenied> DatabaseAccessDeniedReports => Set<DatabaseAccessDenied>();

    // Standard Views - Title (Books)
    public DbSet<BookRequests> BookRequestsReports => Set<BookRequests>();
    public DbSet<BookAccessDenied> BookAccessDeniedReports => Set<BookAccessDenied>();
    public DbSet<BookUsageByAccessType> BookUsageByAccessTypeReports => Set<BookUsageByAccessType>();

    // Standard Views - Title (Journals)
    public DbSet<JournalRequests> JournalRequestsReports => Set<JournalRequests>();
    public DbSet<JournalAccessDenied> JournalAccessDeniedReports => Set<JournalAccessDenied>();
    public DbSet<JournalUsageByAccessType> JournalUsageByAccessTypeReports => Set<JournalUsageByAccessType>();
    public DbSet<JournalRequestsByYop> JournalRequestsByYopReports => Set<JournalRequestsByYop>();

    // Standard Views - Item
    public DbSet<ArticleRequests> ArticleRequestsReports => Set<ArticleRequests>();
    public DbSet<MultimediaRequests> MultimediaRequestsReports => Set<MultimediaRequests>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.ToTable("vendors");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<PlatformReport>(entity =>
        {
            entity.ToTable("pr_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<DatabaseReport>(entity =>
        {
            entity.ToTable("dr_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.DatabaseName).IsRequired().HasColumnName("database_name");
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<TitleReport>(entity =>
        {
            entity.ToTable("tr_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<ItemReport>(entity =>
        {
            entity.ToTable("ir_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Item, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Item).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.ParentTitle).HasColumnName("parent_title");
            entity.Property(e => e.ParentDoi).HasColumnName("parent_doi");
            entity.Property(e => e.ParentProprietaryId).HasColumnName("parent_proprietary_id");
            entity.Property(e => e.ParentIsbn).HasColumnName("parent_isbn");
            entity.Property(e => e.ParentPrintIssn).HasColumnName("parent_print_issn");
            entity.Property(e => e.ParentOnlineIssn).HasColumnName("parent_online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<CostEntry>(entity =>
        {
            entity.ToTable("costs");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ReportType, e.Vendor, e.Name, e.Year, e.Month });
            entity.Property(e => e.ReportType).IsRequired().HasConversion<string>();
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Name).IsRequired();
            entity.Property(e => e.OriginalCurrency).IsRequired().HasColumnName("original_currency");
            entity.Property(e => e.CostInOriginalCurrency).HasColumnName("cost_in_original_currency");
            entity.Property(e => e.CostInLocalCurrency).HasColumnName("cost_in_local_currency");
            entity.Property(e => e.CostInLocalCurrencyWithTax).HasColumnName("cost_in_local_currency_with_tax");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<Setting>(entity =>
        {
            entity.ToTable("settings");
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).IsRequired();
            entity.Property(e => e.Value).IsRequired();
        });

        // Standard View: PR_P1 - Platform Usage
        modelBuilder.Entity<PlatformUsage>(entity =>
        {
            entity.ToTable("pr_p1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: DR_D1 - Database Search & Item Usage
        modelBuilder.Entity<DatabaseSearchUsage>(entity =>
        {
            entity.ToTable("dr_d1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.DatabaseName).IsRequired().HasColumnName("database_name");
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: DR_D2 - Database Access Denied
        modelBuilder.Entity<DatabaseAccessDenied>(entity =>
        {
            entity.ToTable("dr_d2_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.DatabaseName).IsRequired().HasColumnName("database_name");
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_B1 - Book Requests
        modelBuilder.Entity<BookRequests>(entity =>
        {
            entity.ToTable("tr_b1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_B2 - Book Access Denied
        modelBuilder.Entity<BookAccessDenied>(entity =>
        {
            entity.ToTable("tr_b2_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_B3 - Book Usage by Access Type
        modelBuilder.Entity<BookUsageByAccessType>(entity =>
        {
            entity.ToTable("tr_b3_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.AccessType).HasColumnName("access_type");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_J1 - Journal Requests
        modelBuilder.Entity<JournalRequests>(entity =>
        {
            entity.ToTable("tr_j1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_J2 - Journal Access Denied
        modelBuilder.Entity<JournalAccessDenied>(entity =>
        {
            entity.ToTable("tr_j2_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_J3 - Journal Usage by Access Type
        modelBuilder.Entity<JournalUsageByAccessType>(entity =>
        {
            entity.ToTable("tr_j3_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.AccessType).HasColumnName("access_type");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: TR_J4 - Journal Requests by YOP
        modelBuilder.Entity<JournalRequestsByYop>(entity =>
        {
            entity.ToTable("tr_j4_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Title, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.PrintIssn).HasColumnName("print_issn");
            entity.Property(e => e.OnlineIssn).HasColumnName("online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: IR_A1 - Article Requests
        modelBuilder.Entity<ArticleRequests>(entity =>
        {
            entity.ToTable("ir_a1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Item, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Item).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.ParentTitle).HasColumnName("parent_title");
            entity.Property(e => e.ParentDoi).HasColumnName("parent_doi");
            entity.Property(e => e.ParentProprietaryId).HasColumnName("parent_proprietary_id");
            entity.Property(e => e.ParentPrintIssn).HasColumnName("parent_print_issn");
            entity.Property(e => e.ParentOnlineIssn).HasColumnName("parent_online_issn");
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });

        // Standard View: IR_M1 - Multimedia Requests
        modelBuilder.Entity<MultimediaRequests>(entity =>
        {
            entity.ToTable("ir_m1_reports");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Vendor, e.Year, e.Month });
            entity.HasIndex(e => new { e.Item, e.Year, e.Month });
            entity.HasIndex(e => e.FileName);
            entity.Property(e => e.Vendor).IsRequired();
            entity.Property(e => e.Item).IsRequired();
            entity.Property(e => e.Platform).IsRequired();
            entity.Property(e => e.MetricType).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasColumnName("file_name");
            entity.Property(e => e.ImportedAt).HasColumnName("imported_at");
        });
    }
}

// Key-value setting model
public class Setting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}

