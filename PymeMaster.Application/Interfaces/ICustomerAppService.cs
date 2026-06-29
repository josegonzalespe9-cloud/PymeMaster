using PymeMaster.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PymeMaster.Application.Interfaces
{
    public interface ICustomerAppService
    {
        Task<Customer?> BuscarPorDocumentoAsync(string documento, Guid tenantId);
        Task<List<Customer>> GetAllAsync(Guid tenantId);
        Task<Customer?> GetByIdAsync(Guid id, Guid tenantId);
        Task<Customer> CreateAsync(Customer customer, Guid tenantId);
        Task<Customer?> UpdateAsync(Guid id, Customer customer, Guid tenantId);
        Task<bool> DeleteAsync(Guid id, Guid tenantId);
    }
}
