using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using PymeMaster.HttpApi.Hubs;

namespace PymeMaster.HttpApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class SalesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IHubContext<SalesHub> _hubContext;

        public SalesController(ApplicationDbContext context, IHubContext<SalesHub> hubContext)
        {
            _context = context;
            _hubContext = hubContext;
        }

        [HttpPost("generar-venta-formal")]
        public async Task<IActionResult> GenerarVenta([FromBody] Sale ventaRequest)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Extraer el nombre del usuario desde los Claims del Token
                var nombreVendedor = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "Sistema";

                ventaRequest.Vendedor = nombreVendedor; // 👈 Guardamos quién hizo la venta

                var tenantIdClaim = User.FindFirst("TenantId")?.Value;
                if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
                var currentTenantId = Guid.Parse(tenantIdClaim);

                var numeracion = await _context.Series
                    .FirstOrDefaultAsync(s => s.TipoDocumento == ventaRequest.TipoComprobante);

                if (numeracion == null) return BadRequest("Configuración de serie no encontrada.");

                ventaRequest.Id = Guid.NewGuid();
                ventaRequest.TenantId = currentTenantId;
                ventaRequest.FechaEmision = DateTime.Now;
                ventaRequest.Serie = numeracion.Serie;

                numeracion.UltimoCorrelativo++;
                ventaRequest.Correlativo = numeracion.UltimoCorrelativo;
                ventaRequest.EstadoSUNAT = "Pendiente";

                decimal acumuladoTotal = 0;

                foreach (var detalle in ventaRequest.Details)
                {
                    var producto = await _context.Products.FindAsync(detalle.ProductId);
                    if (producto == null) throw new Exception($"Producto con ID {detalle.ProductId} no existe.");

                    if (producto.StockActual < detalle.Cantidad)
                        return BadRequest($"Stock insuficiente para {producto.Nombre}.");

                    detalle.Id = Guid.NewGuid();
                    detalle.SaleId = ventaRequest.Id;
                    detalle.PrecioUnitario = producto.PrecioVenta;
                    detalle.TenantId = currentTenantId;

                    producto.StockActual -= detalle.Cantidad;
                    acumuladoTotal += (detalle.Cantidad * detalle.PrecioUnitario);
                }

                ventaRequest.TotalVenta = acumuladoTotal;
                ventaRequest.TotalIGV = acumuladoTotal * 0.18m / 1.18m;

                _context.Sales.Add(ventaRequest);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // 🔥 SORPRESA: Notificar al Dashboard en Tiempo Real
                // Esto hará que la función 'connection.on' en el dashboard.html se dispare
                await _hubContext.Clients.All.SendAsync("UpdateSalesDashboard");

                return Ok(new
                {
                    Mensaje = "Venta registrada exitosamente en GOD FIRST",
                    Comprobante = $"{ventaRequest.Serie}-{ventaRequest.Correlativo:D8}",
                    Total = ventaRequest.TotalVenta
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, $"Error crítico: {ex.Message}");
            }
        }

        [HttpGet("resumen-hoy")]
        public async Task<IActionResult> GetResumenHoy()
        {
            try
            {

                var tenantIdClaim = User.FindFirst("TenantId")?.Value;
                if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
                var tenantId = Guid.Parse(tenantIdClaim);

                var hoy = DateTime.Today;

                var ventasHoy = await _context.Sales
                    .Where(s => s.TenantId == tenantId && s.FechaEmision.Date == hoy)
                    .ToListAsync();

                return Ok(new
                {
                    totalVentas = ventasHoy.Sum(v => v.TotalVenta),
                    cantidadVentas = ventasHoy.Count,
                    totalIgv = ventasHoy.Sum(v => v.TotalIGV)
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al obtener reporte: {ex.Message}");
            }
        }

        [Authorize]
        [HttpGet("grafico-semanal")]
        public async Task<IActionResult> GetGraficoSemanal()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var hace7Dias = DateTime.Today.AddDays(-6);

            var ventas = await _context.Sales
                .Where(s => s.TenantId == tenantId && s.FechaEmision >= hace7Dias)
                .Select(s => new { s.FechaEmision, s.TotalVenta })
                .ToListAsync();

            // Agrupamos por fecha para que el gráfico tenga un punto por día
            var reporte = ventas
                .GroupBy(v => v.FechaEmision.Date)
                .Select(g => new {
                    fecha = g.Key.ToString("dd/MM"),
                    total = g.Sum(x => x.TotalVenta)
                })
                .OrderBy(x => x.fecha)
                .ToList();

            return Ok(reporte);
        }

        [Authorize]
        [HttpGet("historial")]
        public async Task<IActionResult> GetHistorial()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

            // Traemos las últimas 20 ventas ordenadas por fecha
            var historial = await _context.Sales
                .Where(s => s.TenantId == tenantId)
                .OrderByDescending(s => s.FechaEmision)
                .Take(20)
                .Select(s => new {
                    s.Id,
                    s.TipoComprobante,
                    documento = $"{s.Serie}-{s.Correlativo:D8}",
                    fecha = s.FechaEmision.ToString("dd/MM/yyyy HH:mm"),
                    s.TotalVenta,
                    s.EstadoSUNAT
                })
                .ToListAsync();

            return Ok(historial);
        }

        [Authorize]
        [HttpGet("detalle/{id}")]
        public async Task<IActionResult> GetDetalleVenta(Guid id)
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var tenantId = Guid.Parse(tenantIdClaim);

            // .Include trae los detalles y .ThenInclude trae la información del Producto (como el nombre)
            var venta = await _context.Sales
                .Include(s => s.Details)
                .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId);

            if (venta == null) return NotFound("La venta no existe o no pertenece a su empresa.");

            return Ok(new
            {
                comprobante = $"{venta.Serie}-{venta.Correlativo:D8}",
                fecha = venta.FechaEmision.ToString("dd/MM/yyyy HH:mm"),
                total = venta.TotalVenta,
                tipo = venta.TipoComprobante,
                productos = venta.Details.Select(d => new {
                    nombre = d.Product?.Nombre ?? "Producto no encontrado",
                    cantidad = d.Cantidad,
                    precio = d.PrecioUnitario,
                    subtotal = d.Cantidad * d.PrecioUnitario
                })
            });
        }

        [Authorize]
        [HttpPost("anular/{id}")]
        public async Task<IActionResult> AnularVenta(Guid id)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

                // 1. Cargar venta con sus detalles
                var venta = await _context.Sales
                    .Include(s => s.Details)
                    .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId);

                if (venta == null) return NotFound("Venta no encontrada.");
                if (venta.EstadoSUNAT == "Anulado") return BadRequest("Esta venta ya está anulada.");

                // 2. Reversión de Stock (Bucle de Salud Mental)
                foreach (var detalle in venta.Details)
                {
                    var producto = await _context.Products.FindAsync(detalle.ProductId);
                    if (producto != null) producto.StockActual += detalle.Cantidad;
                }

                // 3. Actualizar Estado
                venta.EstadoSUNAT = "Anulado";

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // 🔥 NOTIFICAR AL DASHBOARD (SignalR)
                await _hubContext.Clients.All.SendAsync("UpdateSalesDashboard");

                return Ok(new { mensaje = "Venta anulada correctamente." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, $"Error crítico: {ex.Message}");
            }
        }

        [Authorize]
        [HttpGet("top-productos")]
        public async Task<IActionResult> GetTopProductos()
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest();
            var tenantId = Guid.Parse(tenantIdClaim);

            // Consultamos los detalles de ventas del Tenant actual
            var top = await _context.SaleDetails
                .Where(d => d.TenantId == tenantId)
                .GroupBy(d => d.Product!.Nombre) // Agrupamos por nombre de producto
                .Select(g => new
                {
                    Nombre = g.Key,
                    Cantidad = g.Sum(x => x.Cantidad),
                    Ingreso = g.Sum(x => x.Cantidad * x.PrecioUnitario)
                })
                .OrderByDescending(x => x.Ingreso) // El que más dinero dejó primero
                .Take(5) // Solo el Top 5
                .ToListAsync();

            return Ok(top);
        }


        [Authorize]
        [HttpGet("rentabilidad-hoy")]
        public async Task<IActionResult> GetRentabilidadHoy()
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest();
            var tenantId = Guid.Parse(tenantIdClaim);

            var hoy = DateTime.Today;

            // Traemos los detalles incluyendo el Producto (para el costo) 
            // y la Venta (para la fecha y el estado)
            var detallesHoy = await _context.SaleDetails
                .Include(d => d.Product)
                .Include(d => d.Sale)
                .Where(d => d.TenantId == tenantId &&
                            d.Sale!.FechaEmision >= hoy &&
                            d.Sale.EstadoSUNAT != "Anulado")
                .ToListAsync();

            decimal totalVenta = detallesHoy.Sum(d => d.Cantidad * d.PrecioUnitario);

            // Calculamos el costo real usando la propiedad PrecioCosto que añadimos al Producto
            decimal totalCosto = detallesHoy.Sum(d => d.Cantidad * (d.Product?.PrecioCosto ?? 0));

            decimal ganancia = totalVenta - totalCosto;

            return Ok(new
            {
                totalCosto = totalCosto,
                totalGanancia = ganancia
            });
        }
    }
}