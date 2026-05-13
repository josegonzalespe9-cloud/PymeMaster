using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.HttpApi.Hubs;
using PymeMaster.Infrastructure;
using System.Security.Claims;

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

        // ==========================================
        // 1. GENERAR VENTA FORMAL
        // ==========================================
        [HttpPost("generar-venta-formal")]
        public async Task<IActionResult> GenerarVenta([FromBody] Sale ventaRequest)
        {
            // Mantenemos el 'using' de la transacción. 
            // Si ocurre una excepción, el 'using' se encarga del Rollback automático al liberar el objeto si no hubo Commit.
            using var transaction = await _context.Database.BeginTransactionAsync();

            // 1. Extraer datos de sesión
            var nombreVendedor = User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var currentTenantId = Guid.Parse(tenantIdClaim);

            // 2. Configuración de numeración
            var numeracion = await _context.Series
                .FirstOrDefaultAsync(s => s.TipoDocumento == ventaRequest.TipoComprobante);

            if (numeracion == null) return BadRequest("Configuración de serie no encontrada.");

            // 3. Preparar cabecera de la venta
            ventaRequest.Id = Guid.NewGuid();
            ventaRequest.TenantId = currentTenantId;
            ventaRequest.UserId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
            ventaRequest.Vendedor = nombreVendedor;
            ventaRequest.FechaEmision = DateTime.Now;
            ventaRequest.Serie = numeracion.Serie;

            numeracion.UltimoCorrelativo++;
            ventaRequest.Correlativo = numeracion.UltimoCorrelativo;
            ventaRequest.EstadoSUNAT = "Pendiente";

            decimal acumuladoTotal = 0;

            // 4. Procesar detalles y stock
            foreach (var detalle in ventaRequest.Details)
            {
                var producto = await _context.Products.FindAsync(detalle.ProductId);
                if (producto == null) return BadRequest($"Producto con ID {detalle.ProductId} no existe.");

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
            await transaction.CommitAsync(); // 🛡️ Todo salió bien, guardamos definitivamente.

            // 5. Notificar a SignalR
            await _hubContext.Clients.All.SendAsync("UpdateSalesDashboard");

            // --- 🚀 RETORNO MAESTRO CON DATOS DEL CLIENTE ---
            var ventaCompleta = await _context.Sales
                .Include(s => s.Details).ThenInclude(d => d.Product)
                .Include(s => s.Customer)
                .Where(s => s.Id == ventaRequest.Id)
                .Select(s => new {
                    documento = $"{s.Serie}-{s.Correlativo:D8}",
                    fecha = s.FechaEmision.ToString("dd/MM/yyyy HH:mm"),
                    vendedor = s.Vendedor,
                    totalVenta = s.TotalVenta,
                    clienteNombre = s.Customer != null ? s.Customer.NombreRazonSocial : "Varios",
                    clienteDoc = s.Customer != null ? s.Customer.Documento : "---",
                    details = s.Details.Select(d => new {
                        cantidad = d.Cantidad,
                        nombreProducto = d.Product != null ? d.Product.Nombre : "Producto",
                        precioUnitario = d.PrecioUnitario
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            return Ok(ventaCompleta);
        }

        // ==========================================
        // 2. RESUMEN HOY
        // ==========================================
        [HttpGet("resumen-hoy")]
        public async Task<IActionResult> GetResumenHoy()
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var tenantId = Guid.Parse(tenantIdClaim);

            var inicioDia = DateTime.Now.Date;
            var finDia = inicioDia.AddDays(1).AddTicks(-1);

            var ventasHoy = await _context.Sales
                .Where(s => s.TenantId == tenantId
                       && s.FechaEmision >= inicioDia
                       && s.FechaEmision <= finDia)
                .ToListAsync();

            return Ok(new
            {
                totalVentas = ventasHoy.Sum(v => v.TotalVenta),
                cantidadVentas = ventasHoy.Count,
                totalIgv = ventasHoy.Sum(v => v.TotalIGV)
            });
        }

        // ==========================================
        // 3. ANULAR VENTA (REVERSIÓN DE STOCK)
        // ==========================================
        [HttpPost("anular/{id}")]
        public async Task<IActionResult> AnularVenta(Guid id)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

            var venta = await _context.Sales
                .Include(s => s.Details)
                .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId);

            if (venta == null) return NotFound("Venta no encontrada.");
            if (venta.EstadoSUNAT == "Anulado") return BadRequest("Esta venta ya está anulada.");

            foreach (var detalle in venta.Details)
            {
                var producto = await _context.Products.FindAsync(detalle.ProductId);
                if (producto != null) producto.StockActual += detalle.Cantidad;
            }

            venta.EstadoSUNAT = "Anulado";

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            await _hubContext.Clients.All.SendAsync("UpdateSalesDashboard");

            return Ok(new { mensaje = "Venta anulada correctamente." });
        }

        // --- LOS DEMÁS MÉTODOS (GET) SON SIMPLES Y NO REQUIEREN TRY-CATCH ---

        [HttpGet("grafico-semanal")]
        public async Task<IActionResult> GetGraficoSemanal()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var hace7Dias = DateTime.Today.AddDays(-6);

            var ventas = await _context.Sales
                .Where(s => s.TenantId == tenantId && s.FechaEmision >= hace7Dias)
                .Select(s => new { s.FechaEmision, s.TotalVenta })
                .ToListAsync();

            var reporte = ventas
                .GroupBy(v => v.FechaEmision.Date)
                .Select(g => new {
                    fecha = g.Key,
                    total = g.Sum(x => x.TotalVenta)
                })
                .OrderBy(x => x.fecha)
                .ToList();

            return Ok(reporte);
        }

        [HttpGet("historial")]
        public async Task<IActionResult> GetHistorial()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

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
                    s.EstadoSUNAT,
                    s.Vendedor
                })
                .ToListAsync();

            return Ok(historial);
        }

        [HttpGet("detalle/{id}")]
        public async Task<IActionResult> GetDetalleVenta(Guid id)
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var tenantId = Guid.Parse(tenantIdClaim);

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

        [HttpGet("top-productos")]
        public async Task<IActionResult> GetTopProductos()
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest();
            var tenantId = Guid.Parse(tenantIdClaim);

            var top = await _context.SaleDetails
                .Where(d => d.TenantId == tenantId)
                .GroupBy(d => d.Product!.Nombre)
                .Select(g => new
                {
                    Nombre = g.Key,
                    Cantidad = g.Sum(x => x.Cantidad),
                    Ingreso = g.Sum(x => x.Cantidad * x.PrecioUnitario)
                })
                .OrderByDescending(x => x.Ingreso)
                .Take(5)
                .ToListAsync();

            return Ok(top);
        }

        [HttpGet("rentabilidad-hoy")]
        public async Task<IActionResult> GetRentabilidadHoy()
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest();
            var tenantId = Guid.Parse(tenantIdClaim);

            var hoy = DateTime.Today;

            var detallesHoy = await _context.SaleDetails
                .Include(d => d.Product)
                .Include(d => d.Sale)
                .Where(d => d.TenantId == tenantId &&
                            d.Sale!.FechaEmision >= hoy &&
                            d.Sale.EstadoSUNAT != "Anulado")
                .ToListAsync();

            decimal totalVenta = detallesHoy.Sum(d => d.Cantidad * d.PrecioUnitario);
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