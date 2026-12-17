using API1.Common;
using API1.Context;
using API1.DTOs.app;
using API1.Helpers;
using API1.Hubs;
using API1.Models;
using AutoMapper;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using WebPush;

namespace API1.RN.app
{
    public class NotificacionRN
    {
        private readonly NotasDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IMapper _mapper;
        private readonly IHubContext<NotasHub> _hubContext;
        private readonly ILogger<NotificacionRN> _logger;

        public NotificacionRN(
            NotasDbContext context,
            IConfiguration configuration,
            IMapper mapper,
            IHubContext<NotasHub> hubContext,
            ILogger<NotificacionRN> logger)
        {
            _context = context;
            _configuration = configuration;
            _mapper = mapper;
            _hubContext = hubContext;
            _logger = logger;
        }

        private static bool TryGetUserId(ClaimsPrincipal principal, out int userId)
        {
            var idStr = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(idStr, out userId);
        }

        private (bool Habilitado, string Subject, string PublicKey, string PrivateKey) ObtenerConfigVapid()
        {
            var subject = _configuration["Vapid:Subject"] ?? "mailto:notificaciones@misnotas.local";
            var publicKey = _configuration["Vapid:PublicKey"] ?? string.Empty;
            var privateKey = _configuration["Vapid:PrivateKey"] ?? string.Empty;

            bool habilitado = !string.IsNullOrWhiteSpace(publicKey)
                && !string.IsNullOrWhiteSpace(privateKey)
                && !publicKey.StartsWith("<TU_", StringComparison.OrdinalIgnoreCase)
                && !privateKey.StartsWith("<TU_", StringComparison.OrdinalIgnoreCase);

            return (habilitado, subject, publicKey, privateKey);
        }

        public Result<VapidKeyResponseDTO> GetVapidPublicKey()
        {
            var cfg = ObtenerConfigVapid();
            return Result.Ok(new VapidKeyResponseDTO
            {
                PublicKey = cfg.Habilitado ? cfg.PublicKey : string.Empty,
                Habilitado = cfg.Habilitado
            });
        }

        public async Task<Result<DispositivoPushDTO>> SuscribirAsync(ClaimsPrincipal principal, PushSuscribirDTO dto)
        {
            if (!TryGetUserId(principal, out int userId))
                return Result.Fail401<DispositivoPushDTO>("Usuario no autenticado.");

            if (string.IsNullOrWhiteSpace(dto.Endpoint) ||
                string.IsNullOrWhiteSpace(dto.P256dh) ||
                string.IsNullOrWhiteSpace(dto.Auth))
            {
                return Result.Fail400<DispositivoPushDTO>("Los datos de suscripción push son obligatorios.");
            }

            var endpoint = dto.Endpoint.Trim();
            var nombre = string.IsNullOrWhiteSpace(dto.NombreDispositivo)
                ? "Dispositivo"
                : dto.NombreDispositivo.Trim();

            var existente = await _context.UsuarioPushSuscripciones
                .FirstOrDefaultAsync(s => s.UsuarioId == userId && s.Endpoint == endpoint);

            if (existente != null)
            {
                existente.P256dh = dto.P256dh.Trim();
                existente.Auth = dto.Auth.Trim();
                existente.NombreDispositivo = nombre;
                existente.EstaActivo = true;
            }
            else
            {
                existente = new UsuarioPushSuscripciones
                {
                    UsuarioId = userId,
                    Endpoint = endpoint,
                    P256dh = dto.P256dh.Trim(),
                    Auth = dto.Auth.Trim(),
                    NombreDispositivo = nombre,
                    EstaActivo = true,
                    FechaCreacion = FechaHelper.AhoraBolivia
                };
                _context.UsuarioPushSuscripciones.Add(existente);
            }

            await _context.SaveChangesAsync();

            return Result.Ok(_mapper.Map<DispositivoPushDTO>(existente), "Notificaciones activadas en este dispositivo.");
        }

        public async Task<Result<List<DispositivoPushDTO>>> GetMisDispositivosAsync(ClaimsPrincipal principal)
        {
            if (!TryGetUserId(principal, out int userId))
                return Result.Fail401<List<DispositivoPushDTO>>("Usuario no autenticado.");

            var lista = await _context.UsuarioPushSuscripciones
                .AsNoTracking()
                .Where(s => s.UsuarioId == userId && s.EstaActivo)
                .OrderByDescending(s => s.FechaCreacion)
                .ToListAsync();

            return Result.Ok(_mapper.Map<List<DispositivoPushDTO>>(lista));
        }

        public async Task<Result<object>> EliminarDispositivoAsync(ClaimsPrincipal principal, int id)
        {
            if (!TryGetUserId(principal, out int userId))
                return Result.Fail401<object>("Usuario no autenticado.");

            var entidad = await _context.UsuarioPushSuscripciones
                .FirstOrDefaultAsync(s => s.Id == id && s.UsuarioId == userId && s.EstaActivo);

            if (entidad == null)
                return Result.Fail404<object>("Dispositivo de notificaciones no encontrado.");

            entidad.EstaActivo = false;
            await _context.SaveChangesAsync();

            return Result.Ok("Notificaciones desactivadas en este dispositivo.");
        }

        public async Task NotificarCambioNotaAsync(
            int destinatarioId,
            NotaEventoTiempoRealDTO evento,
            bool enviarPush,
            string? tituloPush = null,
            string? cuerpoPush = null)
        {
            try
            {
                var eventoNombre = evento.Accion == "eliminada" ? "NotaEliminada" : "NotaActualizada";
                await _hubContext.Clients
                    .Group(NotasHub.GrupoUsuario(destinatarioId))
                    .SendAsync(eventoNombre, evento);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo emitir evento SignalR al usuario {UsuarioId}", destinatarioId);
            }

            if (!enviarPush) return;

            var cfg = ObtenerConfigVapid();
            if (!cfg.Habilitado) return;

            var suscripciones = await _context.UsuarioPushSuscripciones
                .Where(s => s.UsuarioId == destinatarioId && s.EstaActivo)
                .ToListAsync();

            if (suscripciones.Count == 0) return;

            var payload = JsonSerializer.Serialize(new
            {
                title = string.IsNullOrWhiteSpace(tituloPush) ? "Mis Notas" : tituloPush,
                body = string.IsNullOrWhiteSpace(cuerpoPush) ? "Tienes una actualización en tus notas." : cuerpoPush,
                notaId = evento.NotaId,
                url = "/"
            });

            var vapid = new VapidDetails(cfg.Subject, cfg.PublicKey, cfg.PrivateKey);
            using var pushClient = new WebPushClient();
            bool huboCambios = false;
            var ahora = FechaHelper.AhoraBolivia;

            foreach (var sub in suscripciones)
            {
                try
                {
                    var pushSub = new PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                    await pushClient.SendNotificationAsync(pushSub, payload, vapid);
                    sub.UltimoEnvio = ahora;
                    huboCambios = true;
                }
                catch (WebPushException ex) when (
                    ex.StatusCode == HttpStatusCode.Gone ||
                    ex.StatusCode == HttpStatusCode.NotFound)
                {
                    sub.EstaActivo = false;
                    huboCambios = true;
                    _logger.LogInformation("Suscripción Push {Id} expirada ({Status}), marcada inactiva.", sub.Id, ex.StatusCode);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error enviando Web Push a suscripción {Id}", sub.Id);
                }
            }

            if (huboCambios)
            {
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo actualizar estado de suscripciones push.");
                }
            }
        }
    }
}
