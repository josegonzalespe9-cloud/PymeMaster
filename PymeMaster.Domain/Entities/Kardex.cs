using System;

namespace PymeMaster.Domain.Entities
{
    public class Kardex : BaseEntity
    {
        public Guid ProductId { get; set; }
        public virtual Product? Product { get; set; }
        public string TipoMovimiento { get; set; } = string.Empty; // "Ingreso" o "Salida"
        public decimal Cantidad { get; set; }
        public decimal StockAnterior { get; set; }
        public decimal StockResultante { get; set; }
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
    }
}
