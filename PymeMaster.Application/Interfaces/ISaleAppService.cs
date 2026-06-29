using PymeMaster.Application.DTOs;
using PymeMaster.Domain.Entities;
using System;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface ISaleAppService
    {
        Task<VentaResponseDto> GenerarVentaAsync(Sale ventaRequest, Guid currentTenantId, Guid userId, string nombreVendedor);
    }
}
