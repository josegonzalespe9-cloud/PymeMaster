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
            try
            {
                // El HasQueryFilter en DbContext asegura que solo veamos lo del Tenant actual
                return await _context.Products.ToListAsync();
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al obtener productos: {ex.Message}");
            }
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
            try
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
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al guardar: {ex.Message}");
            }
        }

        // ==========================================
        // 4. ACTUALIZAR PRODUCTO (EDITAR)
        // ==========================================
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProduct(Guid id, [FromBody] Product product)
        {
            // Manejo de Errores Blindado: Validaciones iniciales
            if (id != product.Id) return BadRequest("El ID de la URL no coincide con el del cuerpo.");

            try
            {
                var productInDb = await _context.Products.FindAsync(id);

                if (productInDb == null) return NotFound("El producto no existe en la base de datos.");

                // Actualización manual de campos (Seguridad de datos)
                productInDb.Nombre = product.Nombre;
                productInDb.CodigoBarras = product.CodigoBarras;
                productInDb.PrecioVenta = product.PrecioVenta;
                productInDb.StockActual = product.StockActual;
                productInDb.UnidadMedida = product.UnidadMedida;

                await _context.SaveChangesAsync();
                return NoContent(); // Éxito (204)
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ProductExists(id)) return NotFound();
                else throw;
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error crítico al actualizar: {ex.Message}");
            }
        }

        // ==========================================
        // 5. ELIMINAR PRODUCTO
        // ==========================================
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(Guid id)
        {
            try
            {
                var product = await _context.Products.FindAsync(id);
                if (product == null) return NotFound();

                _context.Products.Remove(product);
                await _context.SaveChangesAsync();

                return NoContent();
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al eliminar: {ex.Message}");
            }
        }

        // --- MÉTODOS AUXILIARES ---
        private bool ProductExists(Guid id)
        {
            return _context.Products.Any(e => e.Id == id);
        }
    }
}