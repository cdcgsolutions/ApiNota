using API1.Common;
using API1.Context;
using API1.DTOs;
using API1.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace API1.RN
{
    public class AuthRN
    {
        private readonly IConfiguration _configuration;
        private readonly NotasDbContext _context;

        public AuthRN(IConfiguration configuration, NotasDbContext context)
        {
            _configuration = configuration;
            _context = context;
        }

        public async Task<Result<AuthResponseDTO>> LoginAsync(LoginRequestDTO request)
        {
            if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.Password))
                return Result.Fail400<AuthResponseDTO>("Credenciales incompletas.");

            var loginInput = request.UserName.Trim().ToLower();
            var user = await _context.Usuarios
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.EstaActivo && u.NombreUsuario.ToLower() == loginInput);

            if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
                return Result.Fail401<AuthResponseDTO>("Usuario o contraseña incorrectos.");

            var tieneHuella = await _context.UsuarioCredencialesBiometricas
                .AnyAsync(c => c.UsuarioId == user.Id && c.EstaActivo);

            return Result.Ok(GenerateJwtToken(user, tieneHuella), "Inicio de sesión exitoso.");
        }

        public async Task<Result<UserProfileDTO>> GetProfileAsync(ClaimsPrincipal principal)
        {
            var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int userId))
                return Result.Fail401<UserProfileDTO>("Usuario no autenticado o token inválido.");

            var user = await _context.Usuarios
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId && u.EstaActivo);

            if (user == null)
                return Result.Fail401<UserProfileDTO>("Usuario no encontrado o inactivo.");

            var tieneHuella = await _context.UsuarioCredencialesBiometricas
                .AnyAsync(c => c.UsuarioId == user.Id && c.EstaActivo);

            var tieneNotificaciones = await _context.UsuarioPushSuscripciones
                .AnyAsync(s => s.UsuarioId == user.Id && s.EstaActivo);

            var destinatarios = await _context.Usuarios
                .AsNoTracking()
                .Where(u => u.EstaActivo && u.Id != userId)
                .OrderBy(u => u.Nombre)
                .Select(u => new UsuarioSimpleDTO
                {
                    Id = u.Id,
                    NombreUsuario = u.NombreUsuario,
                    Nombre = u.Nombre
                })
                .ToListAsync();

            return Result.Ok(new UserProfileDTO
            {
                Id = user.Id,
                NombreUsuario = user.NombreUsuario,
                Nombre = user.Nombre,
                Rol = user.Rol,
                TieneHuellaActiva = tieneHuella,
                TieneNotificacionesActivas = tieneNotificaciones,
                Destinatarios = destinatarios
            });
        }

        public AuthResponseDTO GenerateJwtToken(Usuarios user, bool tieneHuellaActiva)
        {
            var keyString = _configuration["Jwt:Key"] ?? "TuSuperClaveSecretaDeDesarrolloParaProyectosPersonales123456!";
            var issuer = _configuration["Jwt:Issuer"] ?? "ApiNota";
            var audience = _configuration["Jwt:Audience"] ?? "ApiNota";
            var expiresMinutes = int.TryParse(_configuration["Jwt:Expires"] ?? _configuration["Jwt:ExpiresInMinutes"], out var mins) ? mins : 1440;

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.NombreUsuario),
                new("NombreMostrar", user.Nombre),
                new(ClaimTypes.Role, user.Rol),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var expires = DateTime.UtcNow.AddMinutes(expiresMinutes);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expires,
                signingCredentials: credentials
            );

            return new AuthResponseDTO
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                UsuarioId = user.Id,
                NombreUsuario = user.NombreUsuario,
                Nombre = user.Nombre,
                Rol = user.Rol,
                TieneHuellaActiva = tieneHuellaActiva,
                ExpiresAt = expires
            };
        }
    }
}
