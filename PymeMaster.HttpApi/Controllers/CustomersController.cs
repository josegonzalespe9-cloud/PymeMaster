using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PymeMaster.Domain.Entities;
using PymeMaster.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace PymeMaster.HttpApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class CustomersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public CustomersController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet("buscar/{documento}")]
        public async Task<IActionResult> BuscarPorDocumento(string documento)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

            var cliente = await _context.Customers
                .FirstOrDefaultAsync(c => c.Documento == documento && c.TenantId == tenantId);

            if (cliente == null) return NotFound();

            return Ok(cliente);
        }

        [Authorize]
       /* [HttpPost]
        public async Task<IActionResult> CrearCliente([FromBody] Customer nuevoCliente)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);

            nuevoCliente.Id = Guid.NewGuid();
            nuevoCliente.TenantId = tenantId;

            _context.Customers.Add(nuevoCliente);
            await _context.SaveChangesAsync();

            return Ok(nuevoCliente);
        }  */
          
        // Listar todos los clientes del Tenant
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var clientes = await _context.Customers
                .Where(c => c.TenantId == tenantId)
                .OrderBy(c => c.NombreRazonSocial)
                .ToListAsync();
            return Ok(clientes);
        }

        // Obtener un cliente específico para editar
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var cliente = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);

            if (cliente == null) return NotFound();
            return Ok(cliente);
        }

        // Crear o Editar (El Frontend usa PUT para editar y POST para crear)
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Customer customer)
        {
            customer.Id = Guid.NewGuid();
            customer.TenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();
            return Ok(customer);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] Customer customer)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var dbCustomer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);

            if (dbCustomer == null) return NotFound();

            dbCustomer.NombreRazonSocial = customer.NombreRazonSocial;
            dbCustomer.Direccion = customer.Direccion;
            dbCustomer.Email = customer.Email;
            // El documento no lo editamos por seguridad de identidad

            await _context.SaveChangesAsync();
            return Ok(dbCustomer);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var tenantId = Guid.Parse(User.FindFirst("TenantId")!.Value);
            var cliente = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId);

            if (cliente == null) return NotFound();

            _context.Customers.Remove(cliente);
            await _context.SaveChangesAsync();
            return Ok();
        }
    }
}
