using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;

namespace PymeMaster.Infrastructure
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            try
            {
                // 1. Generar hash nativo y válido para la contraseña oficial
                string secureHash = BCrypt.Net.BCrypt.HashPassword("J123456!");

                // 2. Si el usuario antiguo todavía existe, lo actualizamos (correo, nombre y hash)
                var oldUser = await context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == "john.doe@example.com");
                if (oldUser != null)
                {
                    oldUser.Email = "joseGP@gmail.com";
                    oldUser.NombreCompleto = "Jose Gonzales";
                    oldUser.PasswordHash = secureHash;
                    await context.SaveChangesAsync();
                    return;
                }

                // 3. Buscar si existe el usuario joseGP@gmail.com y forzar la actualización de su PasswordHash
                var existingUser = await context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == "joseGP@gmail.com");
                if (existingUser != null)
                {
                    existingUser.PasswordHash = secureHash;
                    await context.SaveChangesAsync();
                }
                else
                {
                    // Buscamos un Tenant base para asignarle
                    var tenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync();
                    if (tenant == null)
                    {
                        tenant = new Tenant
                        {
                            Id = Guid.NewGuid(),
                            Ruc = "20123456789",
                            RazonSocial = "GOD FIRST S.A.C.",
                            Estado = true,
                            FechaRegistro = DateTime.UtcNow
                        };
                        context.Tenants.Add(tenant);
                        await context.SaveChangesAsync();
                    }

                    var adminUser = new User
                    {
                        Id = Guid.NewGuid(),
                        NombreCompleto = "Jose Gonzales",
                        Email = "joseGP@gmail.com",
                        PasswordHash = secureHash,
                        Rol = "Admin",
                        Estado = true,
                        TenantId = tenant.Id
                    };
                    context.Users.Add(adminUser);
                    await context.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                // Manejo estructurado de errores para proteger la salud mental de la aplicación
                Console.WriteLine($"❌ Error en DbSeeder: {ex.Message}");
                throw;
            }
        }
    }
}
