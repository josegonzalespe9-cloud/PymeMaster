using Microsoft.EntityFrameworkCore;
using PymeMaster.Application.Interfaces;
using PymeMaster.Domain.Entities;
using PymeMaster.Domain.Sunat;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PymeMaster.Application.Services
{
    public class NotaAppService : INotaAppService
    {
        private readonly IApplicationDbContext _context;

        public NotaAppService(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<bool> EmitirNotaCreditoAsync(Guid saleId, string tipoNota, string motivo)
        {
            try
            {
                using var transaction = await _context.Database.BeginTransactionAsync();

                // 1. OBTENER VENTA ORIGINAL
                var ventaOriginal = await _context.Sales
                    .Include(s => s.Details)
                    .FirstOrDefaultAsync(s => s.Id == saleId);

                if (ventaOriginal == null)
                    throw new InvalidOperationException($"La venta original con ID {saleId} no existe.");

                if (ventaOriginal.EstadoSUNAT == "Anulado")
                    throw new InvalidOperationException("La venta original ya se encuentra anulada.");

                // 2. DETECTAR SI ES REVERSIÓN DE STOCK (Anulación o Devolución por Ítem)
                bool esReversionStock = tipoNota == TipoNotaCredito.AnulacionOperacion || 
                                       tipoNota == TipoNotaCredito.DevolucionPorItem ||
                                       string.Equals(tipoNota, "Anulación de la Operación", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(tipoNota, "Devolución por Ítem", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(motivo, "Anulación de la Operación", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(motivo, "Devolución por Ítem", StringComparison.OrdinalIgnoreCase);

                if (esReversionStock)
                {
                    // 3. REVERTIR STOCK E INGRESAR EN KÁRDEX
                    foreach (var detalle in ventaOriginal.Details)
                    {
                        var producto = await _context.Products.FindAsync(detalle.ProductId);
                        if (producto == null)
                            throw new InvalidOperationException($"El producto con ID {detalle.ProductId} no existe.");

                        var stockAnterior = producto.StockActual;
                        producto.StockActual += detalle.Cantidad;
                        var stockResultante = producto.StockActual;

                        // Registrar movimiento histórico de Ingreso en el Kárdex
                        var kardexMovimiento = new Kardex
                        {
                            Id = Guid.NewGuid(),
                            ProductId = producto.Id,
                            TipoMovimiento = "Ingreso",
                            Cantidad = detalle.Cantidad,
                            StockAnterior = stockAnterior,
                            StockResultante = stockResultante,
                            FechaRegistro = DateTime.Now,
                            TenantId = ventaOriginal.TenantId
                        };
                        _context.Kardexes.Add(kardexMovimiento);
                    }

                    // 4. ACTUALIZAR ESTADO DE LA VENTA ORIGINAL
                    ventaOriginal.EstadoSUNAT = "Anulado";
                }

                // 5. GUARDAR CAMBIOS Y CONFIRMAR LA TRANSACCIÓN
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException("Ocurrió un error inesperado al emitir la nota de crédito. Detalle: " + ex.Message, ex);
            }
        }
    }
}
