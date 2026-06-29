using System;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface ISunatApiService
    {
        /// <summary>
        /// Envía un comprobante (Factura/Boleta) a la SUNAT de forma asíncrona.
        /// </summary>
        Task<bool> EnviarComprobanteSunatAsync(Guid saleId);

        /// <summary>
        /// Envía una guía de remisión a la SUNAT de forma asíncrona.
        /// </summary>
        Task<bool> EnviarGuiaSunatAsync(Guid tenantId, string numeroGuia, decimal pesoBrutoTotal, string motivoTraslado, string modalidadTransporte, string documentoTransportista, string placaVehiculo);
    }
}
