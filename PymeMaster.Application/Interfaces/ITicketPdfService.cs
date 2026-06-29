using System;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface ITicketPdfService
    {
        Task<byte[]> GenerateTicketPdfAsync(Guid saleId);
    }
}
