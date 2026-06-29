using System.Collections.Generic;

namespace PymeMaster.Application.DTOs
{
    public class VentaResponseDto
    {
        public Guid Id { get; set; }
        public string Documento { get; set; } = string.Empty;
        public string Fecha { get; set; } = string.Empty;
        public string Vendedor { get; set; } = string.Empty;
        public decimal TotalVenta { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDoc { get; set; } = string.Empty;
        public List<VentaDetalleDto> Details { get; set; } = new();
    }

    public class VentaDetalleDto
    {
        public decimal Cantidad { get; set; }
        public string NombreProducto { get; set; } = string.Empty;
        public decimal PrecioUnitario { get; set; }
    }
}
