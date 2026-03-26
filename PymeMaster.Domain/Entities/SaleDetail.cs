using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Entities
{
    public class SaleDetail : BaseEntity
    {
        public Guid SaleId { get; set; }
        public Guid ProductId { get; set; }

        // El signo ? evita errores de validación si el objeto Product no viene en el JSON
        public Sale? Sale { get; set; }
        public virtual Product? Product { get; set; }

        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Subtotal => Cantidad * PrecioUnitario;
    }
}

