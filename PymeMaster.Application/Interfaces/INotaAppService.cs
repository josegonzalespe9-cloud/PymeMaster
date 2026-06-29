using System;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface INotaAppService
    {
        Task<bool> EmitirNotaCreditoAsync(Guid saleId, string tipoNota, string motivo);
    }
}
