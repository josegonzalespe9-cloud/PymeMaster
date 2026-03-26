using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class Customer
    {
        public Guid Id { get; set; }

        // El modificador 'required' soluciona el aviso CS8618
        public required string Documento { get; set; }

        public required string NombreRazonSocial { get; set; }

        public string? Direccion { get; set; } // El '?' significa que este sí puede ser nulo

        public string? Email { get; set; }

        public Guid TenantId { get; set; }
    }
}