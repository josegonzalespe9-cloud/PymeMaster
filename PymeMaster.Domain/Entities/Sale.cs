using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class Sale : BaseEntity
    {
        public Guid UserId { get; set; } // Cambiado de int a Guid
        public DateTime FechaEmision { get; set; } = DateTime.Now;
        public string TipoComprobante { get; set; } = string.Empty;
        public string Serie { get; set; } = string.Empty;
        public int Correlativo { get; set; }
        public decimal TotalIGV { get; set; }
        public decimal TotalVenta { get; set; }
        public string EstadoSUNAT { get; set; } = "Pendiente";
        public Guid? CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public string? Vendedor { get; set; }

        public List<SaleDetail> Details { get; set; } = new List<SaleDetail>();

        // Campos para SUNAT (Agrégalos de una vez para no volver a tocar la clase luego)
        public string? HashFirma { get; set; }
        public string? XmlUrl { get; set; }
        public string? CdrUrl { get; set; }
    }
}
