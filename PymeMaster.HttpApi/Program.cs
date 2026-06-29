using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PymeMaster.Infrastructure;
using System.Text;
using PymeMaster.HttpApi.Hubs;
using PymeMaster.Domain.Interfaces;
using PymeMaster.HttpApi.Services;
using PymeMaster.Application.Interfaces;
using PymeMaster.Application.Services;
using PymeMaster.Infrastructure.FacturacionElectronica;
using QuestPDF.Infrastructure;
using PymeMaster.Infrastructure.Tickets;

// Configurar licencia comunitaria de QuestPDF
QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. SERVICIOS BÁSICOS Y MULTI-TENANT
// ==========================================
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Acceso al contexto HTTP (Vital para el TenantService)
builder.Services.AddHttpContextAccessor();

// Registro del Servicio de Tenant (Scoped: vive lo que dura la petición)
builder.Services.AddScoped<ITenantService, TenantService>();

// Registro del Servicio de Aplicación de Ventas
builder.Services.AddScoped<ISaleAppService, SaleAppService>();

// Registro del Servicio de Aplicación de Clientes
builder.Services.AddScoped<ICustomerAppService, CustomerAppService>();

// Registro del Servicio de Aplicación de Notas (Crédito y Débito)
builder.Services.AddScoped<INotaAppService, NotaAppService>();

// Registro del Servicio de Integración con la SUNAT (Facturación Electrónica UBL 2.1)
builder.Services.AddScoped<ISunatApiService, SunatApiService>();

// Registro del Servicio de Generación de Tickets PDF nativo
builder.Services.AddScoped<ITicketPdfService, TicketPdfService>();

// ==========================================
// 2. BASE DE DATOS
// ==========================================
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Registro de la correspondencia de la interfaz IApplicationDbContext con ApplicationDbContext
builder.Services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());

// ==========================================
// 3. AUTENTICACIÓN (JWT + COOKIES + SIGNALR)
// ==========================================
var jwtKey = builder.Configuration["Jwt:Key"] ?? "Tu_Clave_Secreta_Super_Segura_De_32_Caracteres_Minimo";
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "PymeMasterAPI",
            ValidAudience = "PymeMasterClients",
            IssuerSigningKey = key,
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // Extraer token de la Cookie
                var accessToken = context.Request.Cookies["PymeMaster_AuthToken"];

                // Si hay token en la cookie, lo asignamos a la petición
                if (!string.IsNullOrEmpty(accessToken))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

// ==========================================
// 4. POLÍTICA DE CORS Y SIGNALR
// ==========================================
builder.Services.AddCors(options => {
    options.AddPolicy("AllowAll",
        policy => policy.SetIsOriginAllowed(origin => true)
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials());
});

builder.Services.AddAuthorization();
builder.Services.AddSignalR();

var app = builder.Build();

// ==========================================
// 5. PIPELINE DE MIDDLEWARES (EL ORDEN IMPORTA)
// ==========================================

// 🛡️ 1. Red de seguridad global (Middleware de Excepciones)
app.UseMiddleware<PymeMaster.HttpApi.Middlewares.ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

// 🛡️ 2. Seguridad y Cors
app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();

// ==========================================
// 6. MAPEO DE ENDPOINTS
// ==========================================
app.MapHub<SalesHub>("/salesHub");
app.MapControllers();

// Seeding de base de datos
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbSeeder.SeedAsync(context);
}

app.Run();