using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.Domain.Interfaces; // Importante para reconocer la interfaz
using System.Linq;

namespace PymeMaster.Infrastructure
{
    public class ApplicationDbContext : DbContext
    {
        private readonly ITenantService _tenantService;

        // 🚀 CORRECCIÓN: El constructor ahora recibe ITenantService
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantService tenantService)
            : base(options)
        {
            _tenantService = tenantService;
        }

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

            // 1. CONFIGURACIÓN DE ENTIDAD TENANT
            modelBuilder.Entity<Tenant>().Ignore(t => t.TenantId);

            // 2. CONFIGURACIÓN DECIMAL (Mantenido)
            foreach (var property in modelBuilder.Model.GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetColumnType("decimal(18,2)");
            }

            // 3. GENERACIÓN DE GUIDS AUTOMÁTICA (Mantenido)
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                var idProperty = entity.FindProperty("Id");
                if (idProperty != null && idProperty.ClrType == typeof(Guid))
                {
                    idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd;
                }
            }

            // 4. 🛡️ FILTRO GLOBAL DE SEGURIDAD (DINÁMICO)
            // Ya no usamos el ID simulado. Obtenemos el ID del usuario actual.
            var currentTenantId = _tenantService.GetTenantId();

            modelBuilder.Entity<Product>().HasQueryFilter(p => p.TenantId == currentTenantId);
            modelBuilder.Entity<Sale>().HasQueryFilter(s => s.TenantId == currentTenantId);
            modelBuilder.Entity<SaleDetail>().HasQueryFilter(sd => sd.TenantId == currentTenantId);
            modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == currentTenantId);
            modelBuilder.Entity<Series>().HasQueryFilter(sr => sr.TenantId == currentTenantId);

            // 5. REGLAS DE INTEGRIDAD (Opcional pero recomendado para tu Salud Mental)
            // Evita borrar un producto si ya tiene ventas registradas.
            modelBuilder.Entity<SaleDetail>()
                .HasOne(d => d.Product)
                .WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}