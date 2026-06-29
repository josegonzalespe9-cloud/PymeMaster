using Microsoft.EntityFrameworkCore;
using PymeMaster.Application.Interfaces;
using PymeMaster.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PymeMaster.Application.Services
{
    public class CustomerAppService : ICustomerAppService
    {
        private readonly IApplicationDbContext _context;

        public CustomerAppService(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Customer?> BuscarPorDocumentoAsync(string documento, Guid tenantId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(documento))
                    throw new ArgumentException("El documento de búsqueda no puede estar vacío.", nameof(documento));

                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                return await _context.Customers
                    .FirstOrDefaultAsync(c => c.Documento == documento.Trim() && c.TenantId == tenantId);
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException("Error de infraestructura al buscar el cliente por documento: " + ex.Message, ex);
            }
        }

        public async Task<List<Customer>> GetAllAsync(Guid tenantId)
        {
            try
            {
                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                return await _context.Customers
                    .Where(c => c.TenantId == tenantId)
                    .OrderBy(c => c.NombreRazonSocial)
                    .ToListAsync();
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException("Error de infraestructura al listar los clientes: " + ex.Message, ex);
            }
        }

        public async Task<Customer?> GetByIdAsync(Guid id, Guid tenantId)
        {
            try
            {
                if (id == Guid.Empty)
                    throw new ArgumentException("El ID del cliente no es válido.", nameof(id));

                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                return await _context.Customers
                    .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException("Error de infraestructura al obtener el cliente por ID: " + ex.Message, ex);
            }
        }

        public async Task<Customer> CreateAsync(Customer customer, Guid tenantId)
        {
            try
            {
                // ==========================================================
                // 1. VALIDACIÓN DE PARÁMETROS Y DOCUMENTOS (DNI/RUC)
                // ==========================================================
                if (customer == null)
                    throw new ArgumentNullException(nameof(customer), "La información del cliente no puede ser nula.");

                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                if (string.IsNullOrWhiteSpace(customer.Documento))
                    throw new ArgumentException("El documento de identidad no puede estar vacío.");

                if (string.IsNullOrWhiteSpace(customer.NombreRazonSocial))
                    throw new ArgumentException("El nombre o razón social no puede estar vacío.");

                var documentoLimpio = customer.Documento.Trim();
                if (documentoLimpio.Length != 8 && documentoLimpio.Length != 11)
                    throw new ArgumentException("El documento de identidad debe tener exactamente 8 dígitos (DNI) u 11 dígitos (RUC).");

                if (!documentoLimpio.All(char.IsDigit))
                    throw new ArgumentException("El documento de identidad debe estar compuesto únicamente por dígitos.");

                // ==========================================================
                // 2. CONTROL DE DUPLICADOS EN EL TENANT
                // ==========================================================
                var existeDuplicado = await _context.Customers
                    .AnyAsync(c => c.Documento == documentoLimpio && c.TenantId == tenantId);

                if (existeDuplicado)
                    throw new InvalidOperationException($"Ya existe un cliente registrado con el documento '{documentoLimpio}' en su empresa.");

                // ==========================================================
                // 3. PERSISTENCIA EN BASE DE DATOS
                // ==========================================================
                customer.Id = Guid.NewGuid();
                customer.TenantId = tenantId;
                customer.Documento = documentoLimpio;

                _context.Customers.Add(customer);
                await _context.SaveChangesAsync();

                return customer;
            }
            catch (Exception ex) when (ex is not ArgumentException && ex is not ArgumentNullException && ex is not InvalidOperationException)
            {
                throw new InvalidOperationException("Error inesperado en la base de datos al registrar el cliente: " + ex.Message, ex);
            }
        }

        public async Task<Customer?> UpdateAsync(Guid id, Customer customer, Guid tenantId)
        {
            try
            {
                // ==========================================================
                // 1. VALIDACIÓN DE PARÁMETROS Y DOCUMENTOS (DNI/RUC)
                // ==========================================================
                if (customer == null)
                    throw new ArgumentNullException(nameof(customer), "La información del cliente no puede ser nula.");

                if (id == Guid.Empty)
                    throw new ArgumentException("El ID del cliente no es válido.", nameof(id));

                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                if (string.IsNullOrWhiteSpace(customer.NombreRazonSocial))
                    throw new ArgumentException("El nombre o razón social no puede estar vacío.");

                // ==========================================================
                // 2. CONTROL DE DUPLICADOS EN EL TENANT
                // ==========================================================
                var dbCustomer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);

                if (dbCustomer == null)
                    throw new KeyNotFoundException("El cliente solicitado no existe en la empresa seleccionada.");

                // ==========================================================
                // 3. PERSISTENCIA EN BASE DE DATOS
                // ==========================================================
                dbCustomer.NombreRazonSocial = customer.NombreRazonSocial;
                dbCustomer.Direccion = customer.Direccion;
                dbCustomer.Email = customer.Email;
                // Nota: El documento de identidad no se edita por seguridad

                await _context.SaveChangesAsync();

                return dbCustomer;
            }
            catch (Exception ex) when (ex is not ArgumentException && ex is not ArgumentNullException && ex is not KeyNotFoundException)
            {
                throw new InvalidOperationException("Error inesperado en la base de datos al actualizar el cliente: " + ex.Message, ex);
            }
        }

        public async Task<bool> DeleteAsync(Guid id, Guid tenantId)
        {
            try
            {
                if (id == Guid.Empty)
                    throw new ArgumentException("El ID del cliente no es válido.", nameof(id));

                if (tenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(tenantId));

                var dbCustomer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);

                if (dbCustomer == null)
                    return false;

                _context.Customers.Remove(dbCustomer);
                await _context.SaveChangesAsync();

                return true;
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException("Error de infraestructura al intentar eliminar el cliente: " + ex.Message, ex);
            }
        }
    }
}
