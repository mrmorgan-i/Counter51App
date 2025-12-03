using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// EF Core implementation of vendor repository
/// </summary>
public class VendorRepository : IVendorRepository
{
    private readonly Counter51DbContext _db;

    public VendorRepository(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Vendor>> GetAllAsync(CancellationToken ct = default)
    {
        return await _db.Vendors
            .OrderBy(v => v.Name)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<Vendor?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return await _db.Vendors.FindAsync([id], ct);
    }

    public async Task<Vendor?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        return await _db.Vendors
            .FirstOrDefaultAsync(v => v.Name == name, ct);
    }

    public async Task<Vendor> AddAsync(Vendor vendor, CancellationToken ct = default)
    {
        vendor.CreatedAt = DateTime.UtcNow;
        vendor.UpdatedAt = DateTime.UtcNow;

        _db.Vendors.Add(vendor);
        await _db.SaveChangesAsync(ct);

        return vendor;
    }

    public async Task UpdateAsync(Vendor vendor, CancellationToken ct = default)
    {
        var existing = await _db.Vendors.FindAsync([vendor.Id], ct)
            ?? throw new InvalidOperationException($"Vendor with ID {vendor.Id} not found");

        existing.Name = vendor.Name;
        existing.BaseUrl = vendor.BaseUrl;
        existing.CustomerId = vendor.CustomerId;
        existing.RequestorId = vendor.RequestorId;
        existing.ApiKey = vendor.ApiKey;
        existing.Platform = vendor.Platform;
        existing.IsNonSushi = vendor.IsNonSushi;
        existing.Description = vendor.Description;
        existing.Companies = vendor.Companies;
        existing.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var vendor = await _db.Vendors.FindAsync([id], ct);
        if (vendor is not null)
        {
            _db.Vendors.Remove(vendor);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> ExistsAsync(string name, CancellationToken ct = default)
    {
        return await _db.Vendors.AnyAsync(v => v.Name == name, ct);
    }
}

