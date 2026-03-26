using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class Series
    {
        public int Id { get; set; }
        public Guid TenantId { get; set; }
        public string TipoDocumento { get; set; } = string.Empty; // 'Boleta' o 'Factura'
        public string Serie { get; set; } = string.Empty;          // 'B001' o 'F001'
        public int UltimoCorrelativo { get; set; }
    }
}
