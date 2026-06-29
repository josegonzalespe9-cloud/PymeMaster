using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PymeMaster.Domain.Entities;
using PymeMaster.Application.Interfaces;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace PymeMaster.HttpApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class CustomersController : ControllerBase
    {
        private readonly ICustomerAppService _customerAppService;

        public CustomersController(ICustomerAppService customerAppService)
        {
            _customerAppService = customerAppService;
        }

        [HttpGet("buscar/{documento}")]
        public async Task<IActionResult> BuscarPorDocumento(string documento)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var cliente = await _customerAppService.BuscarPorDocumentoAsync(documento, tenantId);

            if (cliente == null) return NotFound();

            return Ok(cliente);
        }

        // Listar todos los clientes del Tenant
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var clientes = await _customerAppService.GetAllAsync(tenantId);
            return Ok(clientes);
        }

        // Obtener un cliente específico para editar
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var cliente = await _customerAppService.GetByIdAsync(id, tenantId);

            if (cliente == null) return NotFound();
            return Ok(cliente);
        }

        // Crear Cliente
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Customer customer)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            try
            {
                var nuevoCliente = await _customerAppService.CreateAsync(customer, tenantId);
                return Ok(nuevoCliente);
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
                return StatusCode(500, $"Error interno al crear el cliente: {ex.Message}");
            }
        }

        // Editar Cliente
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] Customer customer)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            try
            {
                var clienteActualizado = await _customerAppService.UpdateAsync(id, customer, tenantId);
                if (clienteActualizado == null) return NotFound();
                return Ok(clienteActualizado);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error interno al actualizar el cliente: {ex.Message}");
            }
        }

        // Eliminar Cliente
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            try
            {
                var eliminado = await _customerAppService.DeleteAsync(id, tenantId);
                if (!eliminado) return NotFound("Cliente no encontrado.");
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error interno al eliminar el cliente: {ex.Message}");
            }
        }
    }
}
