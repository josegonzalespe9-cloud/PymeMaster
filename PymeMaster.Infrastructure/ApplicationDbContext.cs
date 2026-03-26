using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using System.Linq; // Asegúrate de tener este using para el SelectMany

namespace PymeMaster.Infrastructure
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Series> Series { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Sale> Sales { get; set; }
        public DbSet<SaleDetail> SaleDetails { get; set; }
        public DbSet<Customer> Customers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Tenant>().Ignore(t => t.TenantId);

            // 1. CONFIGURACIÓN DECIMAL (Excelente práctica)
            foreach (var property in modelBuilder.Model.GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetColumnType("decimal(18,2)");
            }

            // 2. CONFIGURACIÓN SALE DETAIL (CORREGIDO)
            // Borramos el bloque de 'HasComputedColumnSql'. 
            // EF ignorará 'Subtotal' porque en la clase SaleDetail no tiene un 'set'.

            // 3. GENERACIÓN DE GUIDS
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                var idProperty = entity.FindProperty("Id");
                if (idProperty != null && idProperty.ClrType == typeof(Guid))
                {
                    idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd;
                }
            }

            // 4. FILTRO GLOBAL DE SEGURIDAD
            // Nota: Esto es temporal para desarrollo, luego usaremos el TenantId del usuario logueado.
            var tenantIdSimulado = Guid.Parse("bdec043f-009c-4052-ba75-231dbbc74d71");

            modelBuilder.Entity<Product>().HasQueryFilter(p => p.TenantId == tenantIdSimulado);
            modelBuilder.Entity<Sale>().HasQueryFilter(s => s.TenantId == tenantIdSimulado);
            modelBuilder.Entity<SaleDetail>().HasQueryFilter(sd => sd.TenantId == tenantIdSimulado);
            modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == tenantIdSimulado);
        }
    }
}