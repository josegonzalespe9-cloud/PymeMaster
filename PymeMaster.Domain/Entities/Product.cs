using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class Product : BaseEntity
    {
        public string Nombre { get; set; } = string.Empty;
        public string? CodigoBarras { get; set; }
        public decimal PrecioCosto { get; set; }
        public decimal PrecioVenta { get; set; }
        public decimal StockActual { get; set; }
        public string UnidadMedida { get; set; } = "NIU";
        public bool IsDeleted { get; set; } = false;
    }
}
