using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PymeMaster.Domain.Entities;
using PymeMaster.Infrastructure;
using System.Security.Claims;

namespace PymeMaster.HttpApi.Controllers
{
    [Authorize] // 🛡️ Seguridad: Requiere sesión activa
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ProductsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // 1. LISTAR PRODUCTOS
        // ==========================================
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Product>>> GetProducts()
        {
            // El Middleware atrapará cualquier error de conexión a la BD
            return await _context.Products.Where(p => !p.IsDeleted).ToListAsync();
        }

        // ==========================================
        // 2. OBTENER PRODUCTO POR ID (Para Edición)
        // ==========================================
        [HttpGet("{id}")]
        public async Task<ActionResult<Product>> GetProduct(Guid id)
        {
            var product = await _context.Products.FindAsync(id);

            if (product == null) return NotFound("Producto no encontrado.");

            return product;
        }

        // ==========================================
        // 3. CREAR PRODUCTO
        // ==========================================
        [HttpPost]
        public async Task<ActionResult<Product>> PostProduct(Product product)
        {
            var tenantIdClaim = User.FindFirst("TenantId")?.Value;

            if (string.IsNullOrEmpty(tenantIdClaim))
                return BadRequest("Sesión inválida: No se encontró el Tenant.");

            product.Id = Guid.NewGuid();
            product.TenantId = Guid.Parse(tenantIdClaim);

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, product);
        }

        // ==========================================
        // 4. ACTUALIZAR PRODUCTO (EDITAR)
        // ==========================================
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProduct(Guid id, [FromBody] Product product)
        {
            if (id != product.Id) return BadRequest("El ID de la URL no coincide con el del cuerpo.");

            var productInDb = await _context.Products.FindAsync(id);

            if (productInDb == null) return NotFound("El producto no existe en la base de datos.");

            // --- ACTUALIZACIÓN MANUAL (Seguridad de datos y Salud Mental) ---
            productInDb.Nombre = product.Nombre;
            productInDb.CodigoBarras = product.CodigoBarras;
            productInDb.PrecioCosto = product.PrecioCosto;
            productInDb.PrecioVenta = product.PrecioVenta;
            productInDb.StockActual = product.StockActual;
            productInDb.UnidadMedida = product.UnidadMedida ?? "Unidad";

            await _context.SaveChangesAsync();

            return Ok(new { mensaje = "Producto actualizado con éxito" });
        }

        // ==========================================
        // 5. ELIMINAR PRODUCTO
        // ==========================================
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(Guid id)
        {
            var product = await _context.Products.FindAsync(id);

            if (product == null) return NotFound("El producto que intenta eliminar no existe.");

            product.IsDeleted = true;
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}