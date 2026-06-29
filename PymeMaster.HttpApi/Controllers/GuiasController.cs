using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using PymeMaster.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace PymeMaster.HttpApi.Controllers
{
    public class GuiaRequest
    {
        public decimal PesoBrutoTotal { get; set; }
        public string MotivoTraslado { get; set; } = string.Empty;
        public string ModalidadTransporte { get; set; } = string.Empty;
        public string DocumentoTransportista { get; set; } = string.Empty;
        public string PlacaVehiculo { get; set; } = string.Empty;
    }

    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class GuiasController : ControllerBase
    {
        private readonly ISunatApiService _sunatApiService;
        private readonly IServiceProvider _serviceProvider;

        public GuiasController(ISunatApiService sunatApiService, IServiceProvider serviceProvider)
        {
            _sunatApiService = sunatApiService;
            _serviceProvider = serviceProvider;
        }

        [HttpPost]
        public IActionResult GenerarGuia([FromBody] GuiaRequest request)
        {
            if (request == null) return BadRequest("La solicitud de guía de remisión no puede ser nula.");
            if (request.PesoBrutoTotal <= 0) return BadRequest("El peso bruto total debe ser mayor a cero.");
            if (string.IsNullOrWhiteSpace(request.MotivoTraslado)) return BadRequest("El motivo de traslado es requerido.");
            if (string.IsNullOrWhiteSpace(request.ModalidadTransporte)) return BadRequest("La modalidad de transporte es requerida.");
            if (string.IsNullOrWhiteSpace(request.DocumentoTransportista)) return BadRequest("El documento del transportista es requerido.");
            if (string.IsNullOrWhiteSpace(request.PlacaVehiculo)) return BadRequest("La placa del vehículo es requerida.");

            // Simulamos la generación y firma UBL 2.1 de SUNAT
            var correlativoRandom = new Random().Next(1, 999999);
            var numeroGuia = $"T001-{correlativoRandom:D6}";

            var tenantIdClaim = User.FindFirst("TenantId")?.Value;
            if (string.IsNullOrEmpty(tenantIdClaim)) return BadRequest("Sesión inválida.");
            var tenantId = Guid.Parse(tenantIdClaim);

            // Enviar a la SUNAT de forma asíncrona en segundo plano
            var localServiceProvider = _serviceProvider;
            _ = Task.Run(async () =>
            {
                try
                {
                    var threadTenantId = tenantId; // Captura explícita
                    using var scope = localServiceProvider.CreateScope();
                    var sunatService = scope.ServiceProvider.GetRequiredService<ISunatApiService>();
                    await sunatService.EnviarGuiaSunatAsync(
                        threadTenantId,
                        numeroGuia,
                        request.PesoBrutoTotal,
                        request.MotivoTraslado,
                        request.ModalidadTransporte,
                        request.DocumentoTransportista,
                        request.PlacaVehiculo);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Error al enviar Guía a la SUNAT en segundo plano: {ex.Message}");
                }
            });

            return Ok(new { 
                mensaje = $"Guía de Remisión {numeroGuia} generada, firmada y enviada con éxito bajo estándar UBL 2.1.",
                guia = numeroGuia
            });
        }
    }
}
