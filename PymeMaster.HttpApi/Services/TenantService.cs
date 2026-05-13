using Microsoft.AspNetCore.Http;
using PymeMaster.Domain.Interfaces;
using System;
using System.Security.Claims;

namespace PymeMaster.HttpApi.Services
{
    public class TenantService : ITenantService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public TenantService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public Guid GetTenantId()
        {
            // 🛡️ SEGURIDAD 1: Verificamos si existe el contexto de la petición.
            // Si es nulo (como en Migraciones), salimos de inmediato con Guid.Empty.
            if (_httpContextAccessor.HttpContext == null)
            {
                return Guid.Empty;
            }

            // 🛡️ SEGURIDAD 2: Buscamos el Claim. Usamos el operador ?. para evitar errores.
            var claim = _httpContextAccessor.HttpContext.User.FindFirst("TenantId")?.Value;

            // 🛡️ SEGURIDAD 3: Si no hay token o no tiene el TenantId, devolvemos vacío.
            if (string.IsNullOrEmpty(claim))
            {
                return Guid.Empty;
            }

            return Guid.Parse(claim);
        }
    }
}