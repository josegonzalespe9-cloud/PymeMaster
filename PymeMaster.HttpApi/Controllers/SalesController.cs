using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.HttpApi.Hubs;
using PymeMaster.Infrastructure;
using System.Security.Claims;
using PymeMaster.Application.Interfaces;
using PymeMaster.Application.DTOs;
using Microsoft.Extensions.DependencyInjection;

namespace PymeMaster.HttpApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class SalesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IHubContext<SalesHub> _hubContext;
        private readonly ISaleAppService _saleAppService;
        private readonly ISunatApiService _sunatApiService;
        private readonly IServiceProvider _serviceProvider;

        public SalesController(
            ApplicationDbContext context, 
            IHubContext<SalesHub> hubContext, 
            ISaleAppService saleAppService, 
            ISunatApiService sunatApiService,
            IServiceProvider serviceProvider)
        {
            _context = context;
            _hubContext = hubContext;
            _saleAppService = saleAppService;
            _sunatApiService = sunatApiService;
            _serviceProvider = serviceProvider;
        }

        // ==========================================
        // 1. GENERAR VENTA FORMAL
        // ==========================================
        [HttpPost("generar-venta-formal")]
        public async Task<IActionResult> GenerarVenta([FromBody] Sale ventaRequest)
        {
            try
            {
                if (ventaRequest == null) return BadRequest("La solicitud de venta no puede ser nula.");

                if (ventaRequest.TipoComprobante == "Factura")
                {
                    if (ventaRequest.CustomerId == null || ventaRequest.CustomerId == Guid.Empty)
                    {
                        return BadRequest("Según la normativa de SUNAT, las Facturas Electrónicas requieren obligatoriamente un número de RUC de 11 dígitos y una Razón Social válida.");
                    }

                    var customer = await _context.Customers.FindAsync(ventaRequest.CustomerId);
                    if (customer == null || customer.Documento == "00000000" || customer.Documento.Length != 11)
                    {
                        return BadRequest("Según la normativa de SUNAT, las Facturas Electrónicas requieren obligatoriamente un número de RUC de 11 dígitos y una Razón Social válida.");
                    }
                }
            }
            catch (Exception ex)
            {
                return BadRequest($"Error de validación tributaria: {ex.Message}");
            }

            // 1. Extraer datos de sesión
            var nombreVendedor = User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var currentTenantId = Guid.Parse(tenantIdClaim);

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var userId = string.IsNullOrEmpty(userIdClaim) ? Guid.Empty : Guid.Parse(userIdClaim);

            try
            {
                // 2. Invocar el servicio de aplicación
                var result = await _saleAppService.GenerarVentaAsync(ventaRequest, currentTenantId, userId, nombreVendedor);

                // 2.1 Enviar a la SUNAT de forma asíncrona en segundo plano
                var localServiceProvider = _serviceProvider;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var threadTenantId = currentTenantId; // Captura explícita
                        using var scope = localServiceProvider.CreateScope();
                        var sunatService = scope.ServiceProvider.GetRequiredService<ISunatApiService>();
                        await sunatService.EnviarComprobanteSunatAsync(ventaRequest.Id);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"⚠️ Error al enviar comprobante a la SUNAT en segundo plano: {ex.Message}");
                    }
                });

                // 3. Notificar a SignalR en caso de éxito
                await _hubContext.Clients.All.SendAsync("UpdateSalesDashboard");

                // 4. Retornar el DTO mapeado
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error interno al generar la venta: {ex.Message}");
            }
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
                .Include(s => s.Customer)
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
                clienteNombre = venta.Customer?.NombreRazonSocial ?? "VARIOS",
                clienteDoc = venta.Customer?.Documento ?? "00000000",
                vendedor = venta.Vendedor ?? "Sistema",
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

        // ==========================================
        // 8. OBTENER COMPROBANTE EN PDF (80MM NATIVO)
        // ==========================================
        [HttpGet("{id}/pdf")]
        public async Task<IActionResult> GetComprobantePdf(Guid id, [FromServices] ITicketPdfService ticketPdfService)
        {
            try
            {
                var pdfBytes = await ticketPdfService.GenerateTicketPdfAsync(id);
                var fileName = $"ticket-{id}.pdf";
                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al generar el PDF del ticket: {ex.Message}");
            }
        }
    }
}