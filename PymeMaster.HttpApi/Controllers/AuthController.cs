using BCrypt.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PymeMaster.Domain.Entities;
using PymeMaster.Infrastructure;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace PymeMaster.HttpApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config;

        public AuthController(ApplicationDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        public class LoginRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == request.Email);

            if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                return Unauthorized("Correo o contraseña incorrectos.");
            }

            var token = GenerarJwtToken(user);

            // --- MEJORA DE SEGURIDAD PARA COOKIES ---
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None, // 👈 Importante para que no la bloquee en localhost
                Expires = DateTime.UtcNow.AddHours(8),
                Path = "/"
            };

            Response.Cookies.Append("PymeMaster_AuthToken", token, cookieOptions);

            return Ok(new
            {
                Usuario = user.NombreCompleto,
                Rol = user.Rol,
                empresa = "GOD FIRST",
                token = token // 👈 ¡ESTA LÍNEA ES LA QUE FALTA!
            });
        }

        [Authorize]
        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

            var userInDb = await _context.Users
                .Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.Id == Guid.Parse(userIdClaim));

            if (userInDb == null) return Unauthorized();

            return Ok(new
            {
                Usuario = userInDb.NombreCompleto,
                // Cambiamos .Nombre por .RazonSocial que es como lo tienes en tu clase
                Empresa = userInDb.Tenant?.RazonSocial ?? "GOD FIRST",
                Rol = userInDb.Rol
            });
        }

        [HttpPost("logout")]
        public IActionResult Logout()
        {
            // --- ELIMINACIÓN EFECTIVA ---
            // Para borrarla, las opciones deben ser idénticas a las del Login (especialmente el Path)
            Response.Cookies.Delete("PymeMaster_AuthToken", new CookieOptions
            {
                Path = "/",
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None
            });

            return Ok(new { Mensaje = "Sesión cerrada correctamente" });
        }

        private string GenerarJwtToken(User user)
        {
            var keyString = _config["Jwt:Key"] ?? "Tu_Clave_Secreta_Super_Segura_De_32_Caracteres_Minimo";
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.NombreCompleto), // 👈 Aseguramos este claim para User.Identity.Name
                new Claim("TenantId", user.TenantId.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Rol)
            };

            var token = new JwtSecurityToken(
                issuer: "PymeMasterAPI",       // 👈 DEBE SER IGUAL AL PROGRAM.CS
                audience: "PymeMasterClients", // 👈 DEBE SER IGUAL AL PROGRAM.CS
                claims: claims,
                expires: DateTime.Now.AddHours(8),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}