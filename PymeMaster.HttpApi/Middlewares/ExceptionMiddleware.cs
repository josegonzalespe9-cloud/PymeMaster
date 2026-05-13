using System.Net;
using System.Text.Json;

namespace PymeMaster.HttpApi.Middlewares
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;
        private readonly IHostEnvironment _env;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                // 1. Logueamos el error para nosotros (Ingenieros)
                _logger.LogError(ex, "Error capturado por el Middleware de PymeMaster");

                // 2. Preparamos la respuesta para el Cliente (Frontend)
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

            var response = new
            {
                StatusCode = context.Response.StatusCode,
                // Mensaje amigable para el usuario
                Message = "Algo salió mal en el servidor de PymeMaster.",
                // El detalle técnico solo se muestra si estás programando (Development)
                Detailed = _env.IsDevelopment() ? exception.Message : "Contacte al soporte técnico."
            };

            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            var json = JsonSerializer.Serialize(response, options);

            await context.Response.WriteAsync(json);
        }
    }
}
