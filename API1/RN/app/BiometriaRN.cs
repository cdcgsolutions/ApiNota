using API1.Common;
using API1.Context;
using API1.DTOs;
using API1.DTOs.app;
using API1.Helpers;
using API1.Models;
using AutoMapper;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using System.Text;

namespace API1.RN.app
{
    public class BiometriaRN
    {
        private readonly NotasDbContext _context;
        private readonly IFido2 _fido2;
        private readonly IMemoryCache _cache;
        private readonly AuthRN _authRN;
        private readonly IMapper _mapper;

        public BiometriaRN(
            NotasDbContext context,
            IFido2 fido2,
            IMemoryCache cache,
            AuthRN authRN,
            IMapper mapper)
        {
            _context = context;
            _fido2 = fido2;
            _cache = cache;
            _authRN = authRN;
            _mapper = mapper;
        }

        private static string RegCacheKey(int userId) => $"fido2:reg:{userId}";
        private static string LoginCacheKey(string key) => $"fido2:login:{key}";

        public async Task<Result<CredentialCreateOptions>> ObtenerOpcionesRegistroAsync(ClaimsPrincipal principal)
        {
            var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int userId))
                return Result.Fail401<CredentialCreateOptions>("Usuario no autenticado.");

            var user = await _context.Usuarios
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId && u.EstaActivo);

            if (user == null)
                return Result.Fail404<CredentialCreateOptions>("Usuario no encontrado.");

            var existentes = await _context.UsuarioCredencialesBiometricas
                .AsNoTracking()
                .Where(c => c.UsuarioId == userId && c.EstaActivo)
                .Select(c => c.CredentialId)
                .ToListAsync();

            var excludeDescriptors = existentes
                .Select(id => new PublicKeyCredentialDescriptor(WebEncoders.Base64UrlDecode(id)))
                .ToList();

            var fidoUser = new Fido2User
            {
                Id = Encoding.UTF8.GetBytes(user.Id.ToString()),
                Name = user.NombreUsuario,
                DisplayName = user.Nombre
            };

            var authSelection = new AuthenticatorSelection
            {
                AuthenticatorAttachment = AuthenticatorAttachment.Platform,
                RequireResidentKey = true,
                UserVerification = UserVerificationRequirement.Required
            };

            var options = _fido2.RequestNewCredential(
                fidoUser,
                excludeDescriptors,
                authSelection,
                AttestationConveyancePreference.None);

            _cache.Set(RegCacheKey(userId), options.ToJson(), TimeSpan.FromMinutes(5));
            return Result.Ok(options);
        }

        public async Task<Result<DispositivoBiometricoDTO>> ConfirmarRegistroAsync(
            ClaimsPrincipal principal,
            BiometriaRegistrarConfirmarDTO dto)
        {
            var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int userId))
                return Result.Fail401<DispositivoBiometricoDTO>("Usuario no autenticado.");

            if (!_cache.TryGetValue(RegCacheKey(userId), out string? jsonOptions) || string.IsNullOrEmpty(jsonOptions))
                return Result.Fail400<DispositivoBiometricoDTO>("El reto de registro expiró. Inténtalo nuevamente.");

            _cache.Remove(RegCacheKey(userId));
            var origOptions = CredentialCreateOptions.FromJson(jsonOptions);

            try
            {
                var success = await _fido2.MakeNewCredentialAsync(
                    dto.AttestationResponse,
                    origOptions,
                    async (args, ct) =>
                    {
                        var credIdStr = WebEncoders.Base64UrlEncode(args.CredentialId);
                        return !await _context.UsuarioCredencialesBiometricas
                            .AnyAsync(c => c.CredentialId == credIdStr, ct);
                    });

                if (success.Result == null)
                    return Result.Fail400<DispositivoBiometricoDTO>(success.ErrorMessage ?? "No se pudo validar la credencial biométrica.");

                var credIdBase64Url = WebEncoders.Base64UrlEncode(success.Result.CredentialId);
                var nuevaCred = new UsuarioCredencialesBiometricas
                {
                    UsuarioId = userId,
                    CredentialId = credIdBase64Url,
                    PublicKey = success.Result.PublicKey,
                    SignCount = success.Result.Counter,
                    NombreDispositivo = string.IsNullOrWhiteSpace(dto.NombreDispositivo) ? "Celular / Dispositivo" : dto.NombreDispositivo.Trim(),
                    EstaActivo = true,
                    FechaCreacion = FechaHelper.AhoraBolivia
                };

                _context.UsuarioCredencialesBiometricas.Add(nuevaCred);
                await _context.SaveChangesAsync();

                return Result.Ok(_mapper.Map<DispositivoBiometricoDTO>(nuevaCred), "Huella registrada correctamente.");
            }
            catch (Exception ex)
            {
                return Result.Fail400<DispositivoBiometricoDTO>($"Error al registrar huella: {ex.Message}");
            }
        }

        public async Task<Result<BiometriaLoginOpcionesResponseDTO>> ObtenerOpcionesLoginAsync(BiometriaLoginOpcionesDTO dto)
        {
            var query = _context.UsuarioCredencialesBiometricas
                .AsNoTracking()
                .Include(c => c.Usuario)
                .Where(c => c.EstaActivo && c.Usuario.EstaActivo);

            if (!string.IsNullOrWhiteSpace(dto.NombreUsuario))
            {
                var username = dto.NombreUsuario.Trim().ToLower();
                query = query.Where(c => c.Usuario.NombreUsuario.ToLower() == username);
            }

            var credenciales = await query.Select(c => c.CredentialId).ToListAsync();
            if (credenciales.Count == 0)
                return Result.Fail404<BiometriaLoginOpcionesResponseDTO>("No hay huella digital registrada para este usuario.");

            var allowDescriptors = credenciales
                .Select(id => new PublicKeyCredentialDescriptor(WebEncoders.Base64UrlDecode(id)))
                .ToList();

            var options = _fido2.GetAssertionOptions(allowDescriptors, UserVerificationRequirement.Required);
            var challengeKey = Guid.NewGuid().ToString("N");
            _cache.Set(LoginCacheKey(challengeKey), options.ToJson(), TimeSpan.FromMinutes(5));

            return Result.Ok(new BiometriaLoginOpcionesResponseDTO
            {
                ChallengeKey = challengeKey,
                Options = options
            });
        }

        public async Task<Result<AuthResponseDTO>> ConfirmarLoginAsync(BiometriaLoginConfirmarDTO dto)
        {
            if (!_cache.TryGetValue(LoginCacheKey(dto.ChallengeKey), out string? jsonOptions) || string.IsNullOrEmpty(jsonOptions))
                return Result.Fail400<AuthResponseDTO>("El reto biométrico expiró. Inténtalo nuevamente.");

            _cache.Remove(LoginCacheKey(dto.ChallengeKey));
            var origOptions = AssertionOptions.FromJson(jsonOptions);

            var credIdStr = WebEncoders.Base64UrlEncode(dto.AssertionResponse.Id);
            var cred = await _context.UsuarioCredencialesBiometricas
                .Include(c => c.Usuario)
                .FirstOrDefaultAsync(c => c.CredentialId == credIdStr && c.EstaActivo && c.Usuario.EstaActivo);

            if (cred == null)
                return Result.Fail401<AuthResponseDTO>("Credencial biométrica no reconocida o desactivada.");

            try
            {
                var res = await _fido2.MakeAssertionAsync(
                    dto.AssertionResponse,
                    origOptions,
                    cred.PublicKey,
                    (uint)cred.SignCount,
                    async (args, ct) =>
                    {
                        var userHandleStr = Encoding.UTF8.GetString(args.UserHandle);
                        return userHandleStr == cred.UsuarioId.ToString();
                    });

                if (res.Status != "ok")
                    return Result.Fail401<AuthResponseDTO>(res.ErrorMessage ?? "Huella no válida.");

                cred.SignCount = res.Counter;
                cred.UltimoUso = FechaHelper.AhoraBolivia;
                await _context.SaveChangesAsync();

                return Result.Ok(_authRN.GenerateJwtToken(cred.Usuario, true), "Acceso con huella exitoso.");
            }
            catch (Exception ex)
            {
                return Result.Fail401<AuthResponseDTO>($"Validación biométrica fallida: {ex.Message}");
            }
        }

        public async Task<Result<List<DispositivoBiometricoDTO>>> GetMisDispositivosAsync(ClaimsPrincipal principal)
        {
            var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int userId))
                return Result.Fail401<List<DispositivoBiometricoDTO>>("Usuario no autenticado.");

            var lista = await _context.UsuarioCredencialesBiometricas
                .AsNoTracking()
                .Where(c => c.UsuarioId == userId && c.EstaActivo)
                .OrderByDescending(c => c.FechaCreacion)
                .ToListAsync();

            return Result.Ok(_mapper.Map<List<DispositivoBiometricoDTO>>(lista));
        }

        public async Task<Result<object>> DesactivarDispositivoAsync(ClaimsPrincipal principal, int id)
        {
            var idClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int userId))
                return Result.Fail401<object>("Usuario no autenticado.");

            var cred = await _context.UsuarioCredencialesBiometricas
                .FirstOrDefaultAsync(c => c.Id == id && c.UsuarioId == userId && c.EstaActivo);

            if (cred == null)
                return Result.Fail404<object>("Dispositivo no encontrado.");

            cred.EstaActivo = false;
            await _context.SaveChangesAsync();

            return Result.Ok("Huella desactivada en ese dispositivo.");
        }
    }
}
