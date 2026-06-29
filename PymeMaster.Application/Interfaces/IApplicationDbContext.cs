using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PymeMaster.Domain.Entities;
using System.Threading;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface IApplicationDbContext
    {
        DbSet<Tenant> Tenants { get; }
        DbSet<Product> Products { get; }
        DbSet<Series> Series { get; }
        DbSet<User> Users { get; }
        DbSet<Sale> Sales { get; }
        DbSet<SaleDetail> SaleDetails { get; }
        DbSet<Customer> Customers { get; }
        DbSet<Kardex> Kardexes { get; }

        DatabaseFacade Database { get; }

        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
        int SaveChanges();
    }
}
