using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.Domain.Interfaces; // Importante para reconocer la interfaz
using PymeMaster.Application.Interfaces; // Para IApplicationDbContext
using System.Linq;

namespace PymeMaster.Infrastructure
{
    public class ApplicationDbContext : DbContext, IApplicationDbContext
    {
        private readonly ITenantService _tenantService;

        public Guid CurrentTenantId => _tenantService.GetTenantId();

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
        public DbSet<Kardex> Kardexes { get; set; }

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
            // Filtro dinámico basado en la propiedad CurrentTenantId de la instancia del DbContext
            modelBuilder.Entity<Product>().HasQueryFilter(p => p.TenantId == CurrentTenantId);
            modelBuilder.Entity<Sale>().HasQueryFilter(s => s.TenantId == CurrentTenantId);
            modelBuilder.Entity<SaleDetail>().HasQueryFilter(sd => sd.TenantId == CurrentTenantId);
            modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == CurrentTenantId);
            modelBuilder.Entity<Series>().HasQueryFilter(sr => sr.TenantId == CurrentTenantId);
            modelBuilder.Entity<Kardex>().HasQueryFilter(k => k.TenantId == CurrentTenantId);

            // 5. REGLAS DE INTEGRIDAD (Opcional pero recomendado para tu Salud Mental)
            // Evita borrar un producto si ya tiene ventas registradas.
            modelBuilder.Entity<SaleDetail>()
                .HasOne(d => d.Product)
                .WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        public override int SaveChanges()
        {
            ApplyTenantId();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            ApplyTenantId();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void ApplyTenantId()
        {
            var tenantId = CurrentTenantId;

            // Evitamos asignar si no hay un TenantId en el contexto (ej. migraciones, seeding, login)
            if (tenantId == Guid.Empty) return;

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State == EntityState.Added)
                {
                    var tenantIdProperty = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "TenantId");
                    if (tenantIdProperty != null && tenantIdProperty.Metadata.ClrType == typeof(Guid))
                    {
                        var currentValue = (Guid)tenantIdProperty.CurrentValue!;
                        if (currentValue == Guid.Empty)
                        {
                            tenantIdProperty.CurrentValue = tenantId;
                        }
                    }
                }
            }
        }
    }
}