using Microsoft.EntityFrameworkCore;
using PymeMaster.Application.Interfaces;
using PymeMaster.Domain.Interfaces;
using PymeMaster.Domain.Entities;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PymeMaster.Infrastructure.Tickets
{
    public class TicketPdfService : ITicketPdfService
    {
        private readonly IApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public TicketPdfService(IApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<byte[]> GenerateTicketPdfAsync(Guid saleId)
        {
            var tenantId = _tenantService.GetTenantId();
            if (tenantId == Guid.Empty)
            {
                throw new UnauthorizedAccessException("Sesión de Tenant no autorizada.");
            }

            var sale = await _context.Sales
                .IgnoreQueryFilters()
                .Include(s => s.Customer)
                .Include(s => s.Details)
                .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(s => s.Id == saleId && s.TenantId == tenantId);

            if (sale == null)
            {
                throw new KeyNotFoundException("La venta especificada no existe o no pertenece al Tenant.");
            }

            // 1. Calcular Datos de Impresión
            string rucEmisor = "20600000001";
            string tipoComprobanteCod = (sale.TipoComprobante == "Factura" || (sale.Serie != null && sale.Serie.StartsWith("F"))) ? "01" : "03";
            string serie = sale.Serie ?? "B001";
            int correlativo = sale.Correlativo;
            decimal totalVentaNum = sale.TotalVenta;
            decimal totalIgvNum = sale.TotalIGV;
            string docCliente = sale.Customer?.Documento ?? "00000000";
            string nombreCliente = "Varios";
            if (sale.Customer != null && !string.IsNullOrEmpty(sale.Customer.NombreRazonSocial))
            {
                string customerName = sale.Customer.NombreRazonSocial.Trim();
                if (docCliente != "00000000" && 
                    !string.Equals(customerName, "Varios", StringComparison.OrdinalIgnoreCase) && 
                    !string.Equals(customerName, "Cliente Varios", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(customerName, "Clientes Varios", StringComparison.OrdinalIgnoreCase))
                {
                    nombreCliente = customerName;
                }
                else
                {
                    nombreCliente = "Varios";
                }
            }
            string tipoDocCliente = docCliente.Length == 11 ? "6" : "1";
            string fechaFormatted = sale.FechaEmision.ToString("yyyy-MM-dd");
            string hashSimulado = "8j2j9A7fK9s2mD1pX9v8z7c6b5n4m3q2w1e0r9t8=";

            // Cadena de código QR oficial de la SUNAT
            string qrString = $"{rucEmisor}|{tipoComprobanteCod}|${serie}|${correlativo:D8}|${totalIgvNum:F2}|${totalVentaNum:F2}|${fechaFormatted}|${tipoDocCliente}|${docCliente}|${hashSimulado}|";

            // Generar QR en bytes PNG usando QRCoder (multiplataforma nativo)
            byte[] qrBytes;
            using (var qrGenerator = new QRCodeGenerator())
            using (var qrCodeData = qrGenerator.CreateQrCode(qrString, QRCodeGenerator.ECCLevel.Q))
            using (var qrCode = new PngByteQRCode(qrCodeData))
            {
                qrBytes = qrCode.GetGraphic(20);
            }

            // 2. Construir Documento QuestPDF
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    // Ancho fijo de 80mm. Alto dinámico calculado de forma aproximada en base al número de ítems.
                    float calculatedHeight = 138 + (sale.Details.Count * 9);
                    
                    page.Size(80, calculatedHeight, Unit.Millimetre);
                    page.MarginTop(3, Unit.Millimetre);
                    page.MarginHorizontal(3, Unit.Millimetre);
                    page.MarginBottom(0.8f, Unit.Millimetre);
                    page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(8.5f).LineHeight(1.2f));

                    page.Content().Column(column =>
                    {
                        // CABECERA EMPRESA
                        column.Item().AlignCenter().Text("GOD FIRST S.A.C.")
                            .Bold().FontSize(11);
                        column.Item().AlignCenter().Text($"R.U.C. N° {rucEmisor}").Bold().FontSize(9);
                        column.Item().AlignCenter().Text("Avenida Javier Prado Este 1024, San Isidro, Lima").FontSize(7.5f);
                        column.Item().AlignCenter().Text("Teléfono: (01) 456-7890").FontSize(7.5f);

                        // LÍNEA DIVISORIA
                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // TIPO Y NUMERO COMPROBANTE
                        string compNombre = sale.TipoComprobante == "Factura" ? "FACTURA ELECTRÓNICA" : "BOLETA DE VENTA ELECTRÓNICA";
                        column.Item().AlignCenter().Text(compNombre).Bold().FontSize(9);
                        column.Item().AlignCenter().Text($"{sale.Serie}-{sale.Correlativo:D8}").Bold().FontSize(9);

                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // DATOS DE VENTA Y CLIENTE
                        column.Item().Text(t =>
                        {
                            t.Span("Fecha de Emisión: ").Bold();
                            t.Span(sale.FechaEmision.ToString("dd/MM/yyyy HH:mm"));
                        });
                        column.Item().Text(t =>
                        {
                            t.Span("Cajero: ").Bold();
                            t.Span(sale.Vendedor ?? "Sistema");
                        });

                        column.Item().PaddingVertical(1).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        column.Item().Text(t =>
                        {
                            t.Span("Cliente: ").Bold();
                            t.Span(nombreCliente);
                        });
                        column.Item().Text(t =>
                        {
                            t.Span("Doc. Identidad: ").Bold();
                            t.Span(docCliente);
                        });

                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // DETALLES DE PRODUCTOS
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(0.12f); // Cantidad (12%)
                                columns.RelativeColumn(0.48f); // Descripción (48%)
                                columns.RelativeColumn(0.18f); // Precio Unitario (18%)
                                columns.RelativeColumn(0.22f); // Total (22%)
                            });

                            table.Header(header =>
                            {
                                header.Cell().Text("Cant").Bold().AlignLeft();
                                header.Cell().Text("Descripción").Bold().AlignLeft();
                                header.Cell().Text("P.Unit").Bold().AlignRight();
                                header.Cell().Text("Total").Bold().AlignRight();
                            });

                            foreach (var detail in sale.Details)
                            {
                                decimal subt = detail.Cantidad * detail.PrecioUnitario;
                                string pNombre = detail.Product?.Nombre ?? "Producto";

                                table.Cell().AlignLeft().Text($"{detail.Cantidad:F2}");
                                table.Cell().AlignLeft().Text(pNombre);
                                table.Cell().AlignRight().Text($"{detail.PrecioUnitario:F2}");
                                table.Cell().AlignRight().Text($"{subt:F2}");
                            }
                        });

                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // TOTALES
                        column.Item().AlignRight().Table(t =>
                        {
                            t.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(0.6f);
                                c.RelativeColumn(0.4f);
                            });

                            t.Cell().AlignRight().Text("Op. Gravadas:");
                            t.Cell().AlignRight().Text($"S/ {(totalVentaNum - totalIgvNum):F2}");

                            t.Cell().AlignRight().Text("I.G.V. (18%):");
                            t.Cell().AlignRight().Text($"S/ {totalIgvNum:F2}");

                            t.Cell().AlignRight().Text("TOTAL A PAGAR:").Bold();
                            t.Cell().AlignRight().Text($"S/ {totalVentaNum:F2}").Bold();
                        });

                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // FISCAL BLOCK Y QR
                        column.Item().AlignCenter().Text("Representación Impresa del Comprobante de Pago Electrónico")
                            .Bold().FontSize(7).AlignCenter();
                        column.Item().AlignCenter().Text("Autorizado mediante Resolución de la SUNAT N° 034-2020")
                            .FontSize(7).AlignCenter();

                        // Imagen QR
                        column.Item().AlignCenter().PaddingVertical(4).Width(75).Height(75).Image(qrBytes);

                        column.Item().AlignCenter().Text("Valor de Firma (Hash Digital):").Bold().FontSize(7);
                        column.Item().AlignCenter().Text(hashSimulado).FontSize(6);

                        column.Item().PaddingVertical(2).Text("--------------------------------------------------").FontSize(8).AlignCenter();

                        // AGRADECIMIENTO
                        column.Item().AlignCenter().Text("¡Muchas gracias por su preferencia!").Bold().FontSize(8);
                        column.Item().AlignCenter().Text("Consulte la validez de este comprobante en el portal oficial de la SUNAT.").FontSize(7);
                    });
                });
            });

            return document.GeneratePdf();
        }
    }
}
