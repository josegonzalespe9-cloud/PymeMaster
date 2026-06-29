using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PymeMaster.HttpApi.Controllers
{
    public class CreditNoteRequest
    {
        public Guid SaleId { get; set; }
        public string TipoNota { get; set; } = string.Empty;
        public string Motivo { get; set; } = string.Empty;
    }

    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class NotesController : ControllerBase
    {
        private readonly INotaAppService _notaAppService;
        private readonly IApplicationDbContext _context;
        private readonly ISunatApiService _sunatApiService;
        private readonly IServiceProvider _serviceProvider;

        public NotesController(
            INotaAppService notaAppService, 
            IApplicationDbContext context, 
            ISunatApiService sunatApiService,
            IServiceProvider serviceProvider)
        {
            _notaAppService = notaAppService;
            _context = context;
            _sunatApiService = sunatApiService;
            _serviceProvider = serviceProvider;
        }

        [HttpPost("credit-note")]
        public async Task<IActionResult> EmitirNotaCredito([FromBody] CreditNoteRequest request)
        {
            if (request == null) return BadRequest("La solicitud de nota de crédito no puede ser nula.");
            if (request.SaleId == Guid.Empty) return BadRequest("El ID de la venta original es requerido.");
            if (string.IsNullOrWhiteSpace(request.TipoNota)) return BadRequest("El tipo de nota (Catálogo 09) es requerido.");
            if (string.IsNullOrWhiteSpace(request.Motivo)) return BadRequest("El motivo o sustento es requerido.");

            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var tenantId = Guid.Parse(tenantIdClaim);

            try
            {
                var exito = await _notaAppService.EmitirNotaCreditoAsync(request.SaleId, request.TipoNota, request.Motivo);
                if (exito)
                {
                    // Enviar a la SUNAT de forma asíncrona en segundo plano
                    var localServiceProvider = _serviceProvider;
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            var threadTenantId = tenantId; // Captura explícita
                            using var scope = localServiceProvider.CreateScope();
                            var sunatService = scope.ServiceProvider.GetRequiredService<ISunatApiService>();
                            await sunatService.EnviarComprobanteSunatAsync(request.SaleId);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"⚠️ Error al enviar Nota de Crédito a la SUNAT en segundo plano: {ex.Message}");
                        }
                    });

                    return Ok(new { mensaje = "Nota de crédito emitida con éxito y stock revertido." });
                }
                return BadRequest("No se pudo emitir la nota de crédito.");
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error interno al emitir la nota de crédito: {ex.Message}");
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetNotes()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

            // Consultamos las ventas que han sido anuladas, representando notas de crédito emitidas.
            var notes = await _context.Sales
                .Where(s => s.TenantId == tenantId && s.EstadoSUNAT == "Anulado")
                .OrderByDescending(s => s.FechaEmision)
                .Select(s => new {
                    s.Id,
                    Fecha = s.FechaEmision.ToString("dd/MM/yyyy HH:mm"),
                    DocumentoModificado = $"{s.Serie}-{s.Correlativo:D8}",
                    TipoNota = "Nota de Crédito (07)",
                    Motivo = "Anulación de la Operación",
                    MontoRevertido = s.TotalVenta,
                    EstadoSunat = "Aceptado"
                })
                .ToListAsync();

            return Ok(notes);
        }
    }
}
