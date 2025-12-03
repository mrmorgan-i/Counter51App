using Counter51.Core.Models;

namespace Counter51.Core.Interfaces;

/// <summary>
/// Repository for vendor operations
/// </summary>
public interface IVendorRepository
{
    Task<IReadOnlyList<Vendor>> GetAllAsync(CancellationToken ct = default);
    Task<Vendor?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Vendor?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<Vendor> AddAsync(Vendor vendor, CancellationToken ct = default);
    Task UpdateAsync(Vendor vendor, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsAsync(string name, CancellationToken ct = default);
}

