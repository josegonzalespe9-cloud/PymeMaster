using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class Tenant : BaseEntity
    {
        //public Guid Id { get; set; } = Guid.NewGuid();
        public string Ruc { get; set; } = string.Empty;
        public string RazonSocial { get; set; } = string.Empty;
        public bool Estado { get; set; } = true;
        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
        public string? LogoUrl { get; set; }   // Guarda "assets/img/logo-cliente.png" o un link de la nube
        public string? ColorHex { get; set; }  // Guarda "#00d4ff" o el color que el cliente elija
    }
}
