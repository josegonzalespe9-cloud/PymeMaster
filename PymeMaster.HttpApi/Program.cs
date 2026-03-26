using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PymeMaster.Infrastructure;
using System.Text;
using PymeMaster.HttpApi.Hubs; // Asegúrate de tener este using

var builder = WebApplication.CreateBuilder(args);

// 1. Servicios básicos
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 2. Base de Datos
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3. Configuración de Autenticación con COOKIES y Soporte para SignalR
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
                // Leer token de la Cookie
                var accessToken = context.Request.Cookies["PymeMaster_AuthToken"];

                // Si la petición es para SignalR, el token viene en el query string "access_token"
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/salesHub"))
                {
                    context.Token = accessToken;
                }
                else
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

// 4. Política de CORS (Ajustada para SignalR)
builder.Services.AddCors(options => {
    options.AddPolicy("AllowAll",
        policy => policy.SetIsOriginAllowed(origin => true)
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials());
});

builder.Services.AddAuthorization();
builder.Services.AddSignalR(); // Habilitamos tiempo real

var app = builder.Build();

// --- PIPELINE DE MIDDLEWARE ---

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

app.UseCors("AllowAll");

app.UseAuthentication();
app.UseAuthorization();

// Mapeo del Túnel de SignalR
app.MapHub<SalesHub>("/salesHub");

app.MapControllers();

app.Run();