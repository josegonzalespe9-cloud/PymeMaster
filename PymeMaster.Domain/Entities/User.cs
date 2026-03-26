using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class User : BaseEntity
    {
        public string NombreCompleto { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Rol { get; set; } = "Vendedor";
        public bool Estado { get; set; } = true;

        // --- RELACIÓN CON TENANT (AGREGAR ESTO) ---

        // El ID de la empresa (vinculado a la base de datos)
        //public Guid TenantId { get; set; }

        // La propiedad que permite usar .Include(u => u.Tenant)
        public virtual Tenant? Tenant { get; set; }
    }
}