using Microsoft.EntityFrameworkCore;
using PymeMaster.Application.DTOs;
using PymeMaster.Application.Interfaces;
using PymeMaster.Domain.Entities;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PymeMaster.Application.Services
{
    public class SaleAppService : ISaleAppService
    {
        private readonly IApplicationDbContext _context;

        public SaleAppService(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<VentaResponseDto> GenerarVentaAsync(Sale ventaRequest, Guid currentTenantId, Guid userId, string nombreVendedor)
        {
            // Manejo de errores blindado con try-catch
            try
            {
                // Iniciar la transacción de forma asíncrona
                using var transaction = await _context.Database.BeginTransactionAsync();

                // ==========================================
                // 1. VALIDACIÓN Y EXTRACCIÓN DE PARÁMETROS
                // ==========================================
                if (ventaRequest == null)
                    throw new ArgumentNullException(nameof(ventaRequest), "La solicitud de venta no puede ser nula.");

                if (currentTenantId == Guid.Empty)
                    throw new ArgumentException("El ID del Tenant no es válido.", nameof(currentTenantId));

                if (ventaRequest.Details == null || !ventaRequest.Details.Any())
                    throw new InvalidOperationException("La venta debe tener al menos un detalle de producto.");

                // ==========================================
                // 2. GESTIÓN DE CORRELATIVOS Y SERIES
                // ==========================================
                var numeracion = await _context.Series
                    .FirstOrDefaultAsync(s => s.TipoDocumento == ventaRequest.TipoComprobante);

                if (numeracion == null)
                    throw new InvalidOperationException($"Configuración de serie no encontrada para el tipo de comprobante: '{ventaRequest.TipoComprobante}'.");

                // ==========================================
                // 3. DESCUENTO DE INVENTARIO Y ACUMULACIÓN DE TOTALES
                // ==========================================
                ventaRequest.Id = Guid.NewGuid();
                ventaRequest.TenantId = currentTenantId;
                ventaRequest.UserId = userId;
                ventaRequest.Vendedor = nombreVendedor;
                ventaRequest.FechaEmision = DateTime.Now;
                ventaRequest.Serie = numeracion.Serie;

                numeracion.UltimoCorrelativo++;
                ventaRequest.Correlativo = numeracion.UltimoCorrelativo;
                ventaRequest.EstadoSUNAT = "Pendiente";

                decimal acumuladoTotal = 0;

                foreach (var detalle in ventaRequest.Details)
                {
                    var producto = await _context.Products.FindAsync(detalle.ProductId);
                    if (producto == null)
                        throw new InvalidOperationException($"El producto con ID {detalle.ProductId} no existe.");

                    if (producto.StockActual < detalle.Cantidad)
                        throw new InvalidOperationException($"Stock insuficiente para el producto: {producto.Nombre}. Stock disponible: {producto.StockActual}, solicitado: {detalle.Cantidad}.");

                    var stockAnterior = producto.StockActual;

                    detalle.Id = Guid.NewGuid();
                    detalle.SaleId = ventaRequest.Id;
                    detalle.PrecioUnitario = producto.PrecioVenta;
                    detalle.TenantId = currentTenantId;

                    producto.StockActual -= detalle.Cantidad;
                    var stockResultante = producto.StockActual;
                    acumuladoTotal += (detalle.Cantidad * detalle.PrecioUnitario);

                    // Registrar movimiento histórico en el Kárdex de inventarios
                    var kardexMovimiento = new Kardex
                    {
                        Id = Guid.NewGuid(),
                        ProductId = producto.Id,
                        TipoMovimiento = "Salida",
                        Cantidad = detalle.Cantidad,
                        StockAnterior = stockAnterior,
                        StockResultante = stockResultante,
                        FechaRegistro = DateTime.Now,
                        TenantId = currentTenantId
                    };
                    _context.Kardexes.Add(kardexMovimiento);
                }

                ventaRequest.TotalVenta = acumuladoTotal;
                ventaRequest.TotalIGV = acumuladoTotal * 0.18m / 1.18m;

                // ==========================================
                // 4. PERSISTENCIA TRANSACCIONAL DE LA VENTA
                // ==========================================
                _context.Sales.Add(ventaRequest);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // ==========================================
                // 5. MAPEO Y RETORNO DEL DTO DE RESPUESTA
                // ==========================================
                var ventaCompleta = await _context.Sales
                    .Include(s => s.Details).ThenInclude(d => d.Product)
                    .Include(s => s.Customer)
                    .Where(s => s.Id == ventaRequest.Id)
                    .Select(s => new VentaResponseDto
                    {
                        Id = s.Id,
                        Documento = $"{s.Serie}-{s.Correlativo:D8}",
                        Fecha = s.FechaEmision.ToString("dd/MM/yyyy HH:mm"),
                        Vendedor = s.Vendedor ?? "Sistema",
                        TotalVenta = s.TotalVenta,
                        ClienteNombre = s.Customer != null ? s.Customer.NombreRazonSocial : "Varios",
                        ClienteDoc = s.Customer != null ? s.Customer.Documento : "---",
                        Details = s.Details.Select(d => new VentaDetalleDto
                        {
                            Cantidad = d.Cantidad,
                            NombreProducto = d.Product != null ? d.Product.Nombre : "Producto",
                            PrecioUnitario = d.PrecioUnitario
                        }).ToList()
                    })
                    .FirstOrDefaultAsync();

                if (ventaCompleta == null)
                    throw new InvalidOperationException("No se pudo recuperar la venta registrada de la base de datos.");

                return ventaCompleta;
            }
            catch (Exception ex) when (ex is not ArgumentNullException && ex is not ArgumentException && ex is not InvalidOperationException)
            {
                // Captura excepciones de infraestructura / base de datos y las envuelve en un mensaje descriptivo
                throw new InvalidOperationException("Ocurrió un error inesperado de infraestructura al procesar la venta. Detalle: " + ex.Message, ex);
            }
        }
    }
}
