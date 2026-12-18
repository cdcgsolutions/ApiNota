using API1.Common;
using API1.Context;
using API1.DTOs;
using API1.DTOs.app;
using API1.Helpers;
using API1.Models;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;

namespace API1.RN.app
{
    public class NotasRN
    {
        private const string CachePurgaKey = "Notas_UltimaPurgaHistorial";

        private readonly NotasDbContext _context;
        private readonly IMapper _mapper;
        private readonly NotificacionRN _notificacionRN;
        private readonly IMemoryCache _cache;

        public NotasRN(
            NotasDbContext context,
            IMapper mapper,
            NotificacionRN notificacionRN,
            IMemoryCache cache)
        {
            _context = context;
            _mapper = mapper;
            _notificacionRN = notificacionRN;
            _cache = cache;
        }

        private async Task PurgarHistorialVencidoAsync(CancellationToken c = default)
        {
            if (_cache.TryGetValue(CachePurgaKey, out _)) return;

            var limite = FechaHelper.AhoraBolivia.AddDays(-30);
            var idsVencidas = await _context.Notas
                .Where(n => (n.FechaArchivado != null && n.FechaArchivado <= limite) ||
                            (!n.EstaActivo && (n.FechaActualizacion ?? n.FechaCreacion) <= limite))
                .Select(n => n.Id)
                .ToListAsync(c);

            if (idsVencidas.Count > 0)
            {
                await using var tx = await _context.Database.BeginTransactionAsync(c);
                try
                {
                    await _context.NotaItems
                        .Where(i => idsVencidas.Contains(i.NotaId))
                        .ExecuteDeleteAsync(c);

                    await _context.NotaCompartidos
                        .Where(s => idsVencidas.Contains(s.NotaId))
                        .ExecuteDeleteAsync(c);

                    await _context.Notas
                        .Where(n => idsVencidas.Contains(n.Id))
                        .ExecuteDeleteAsync(c);

                    await tx.CommitAsync(c);
                }
                catch
                {
                    await tx.RollbackAsync(c);
                    return;
                }
            }

            _cache.Set(CachePurgaKey, true, TimeSpan.FromHours(12));
        }

        private static bool TryGetUserId(ClaimsPrincipal principal, out int userId)
        {
            var idStr = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(idStr, out userId);
        }

        private async Task<string> ObtenerActorNombreAsync(ClaimsPrincipal principal, int miId)
        {
            var claim = principal.FindFirst("NombreMostrar")?.Value;
            if (!string.IsNullOrWhiteSpace(claim)) return claim;

            return await _context.Usuarios
                .AsNoTracking()
                .Where(u => u.Id == miId)
                .Select(u => u.Nombre)
                .FirstOrDefaultAsync() ?? "Tu pareja";
        }

        private IQueryable<Notas> QueryVisibles(int miId) =>
            _context.Notas
                .Include(n => n.UsuarioCreador)
                .Include(n => n.NotaItems)
                .Include(n => n.NotaCompartidos)
                    .ThenInclude(c => c.UsuarioDestino)
                .Where(n => n.EstaActivo &&
                    (n.UsuarioCreadorId == miId ||
                     n.NotaCompartidos.Any(c => c.EstaActivo && c.UsuarioDestinoId == miId)));

        private NotaDTO MapConPermisos(Notas entidad, int miId)
        {
            var dto = _mapper.Map<NotaDTO>(entidad);
            dto.EsMia = entidad.UsuarioCreadorId == miId;
            dto.PuedoEditar = dto.EsMia || entidad.NotaCompartidos
                .Any(c => c.EstaActivo && c.UsuarioDestinoId == miId && c.PuedeEditar);
            return dto;
        }

        public async Task<Result<ResponseListDTO<NotaDTO>>> GetPaginadoAsync(
            ClaimsPrincipal principal,
            int pageNumber = 1,
            int pageSize = 20,
            string? vista = "all",
            string? q = null,
            CancellationToken c = default)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<ResponseListDTO<NotaDTO>>("Usuario no autenticado.");

            await PurgarHistorialVencidoAsync(c);

            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 20;

            var query = QueryVisibles(miId).AsNoTracking();
            bool esHistorial = string.Equals(vista?.Trim(), "history", StringComparison.OrdinalIgnoreCase);

            query = esHistorial
                ? query.Where(n => n.FechaArchivado != null)
                : query.Where(n => n.FechaArchivado == null);

            switch (vista?.Trim())
            {
                case "mine":
                    query = query.Where(n => n.UsuarioCreadorId == miId);
                    break;
                case "sharedWithMe":
                    query = query.Where(n => n.UsuarioCreadorId != miId &&
                        n.NotaCompartidos.Any(s => s.EstaActivo && s.UsuarioDestinoId == miId));
                    break;
                case "checklist":
                    query = query.Where(n => n.EsChecklist);
                    break;
                case "note":
                    query = query.Where(n => !n.EsChecklist);
                    break;
                case "pinned":
                    query = query.Where(n => n.EsFijada);
                    break;
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                query = query.Where(n =>
                    n.Titulo.ToLower().Contains(term) ||
                    (n.Contenido != null && n.Contenido.ToLower().Contains(term)) ||
                    n.NotaItems.Any(i => i.EstaActivo && i.Texto.ToLower().Contains(term)));
            }

            var totalItems = await query.CountAsync(c);
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            var entidades = await (esHistorial
                    ? query.OrderByDescending(n => n.FechaArchivado)
                    : query.OrderByDescending(n => n.EsFijada).ThenByDescending(n => n.FechaActualizacion ?? n.FechaCreacion))
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(c);

            var items = entidades.Select(e => MapConPermisos(e, miId)).ToList();

            return Result.Ok(new ResponseListDTO<NotaDTO>
            {
                page = pageNumber,
                quanty = pageSize,
                total = totalPages,
                value = items
            });
        }

        public async Task<Result<NotaDTO>> GetByIdAsync(ClaimsPrincipal principal, int id)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<NotaDTO>("Usuario no autenticado.");

            var entidad = await QueryVisibles(miId)
                .AsNoTracking()
                .FirstOrDefaultAsync(n => n.Id == id);

            if (entidad == null)
                return Result.Fail404<NotaDTO>("Nota no encontrada o sin acceso.");

            return Result.Ok(MapConPermisos(entidad, miId));
        }

        public async Task<Result<NotaDTO>> CrearAsync(ClaimsPrincipal principal, NotaCrearEditarDTO dto)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<NotaDTO>("Usuario no autenticado.");

            if (string.IsNullOrWhiteSpace(dto.Titulo))
                return Result.Fail400<NotaDTO>("El título es obligatorio.");

            if (dto.CompartirConUsuarioId.HasValue)
            {
                if (dto.CompartirConUsuarioId.Value == miId)
                    return Result.Fail400<NotaDTO>("No puedes compartir una nota contigo mismo.");

                var destinoExiste = await _context.Usuarios
                    .AnyAsync(u => u.Id == dto.CompartirConUsuarioId.Value && u.EstaActivo);

                if (!destinoExiste)
                    return Result.Fail400<NotaDTO>("El usuario destinatario no existe o está inactivo.");
            }

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var ahora = FechaHelper.AhoraBolivia;
                var entidad = _mapper.Map<Notas>(dto);
                entidad.Titulo = dto.Titulo.Trim();
                entidad.Contenido = dto.EsChecklist ? null : dto.Contenido?.Trim();
                entidad.UsuarioCreadorId = miId;
                entidad.EstaActivo = true;
                entidad.FechaCreacion = ahora;

                _context.Notas.Add(entidad);
                await _context.SaveChangesAsync();

                if (dto.EsChecklist && dto.Items.Count > 0)
                {
                    int orden = 1;
                    foreach (var itemDto in dto.Items.Where(i => !string.IsNullOrWhiteSpace(i.Texto)))
                    {
                        _context.NotaItems.Add(new NotaItems
                        {
                            NotaId = entidad.Id,
                            Texto = itemDto.Texto.Trim(),
                            Completado = itemDto.Completado,
                            Orden = orden++,
                            EstaActivo = true
                        });
                    }
                }

                if (dto.CompartirConUsuarioId.HasValue)
                {
                    _context.NotaCompartidos.Add(new NotaCompartidos
                    {
                        NotaId = entidad.Id,
                        UsuarioDestinoId = dto.CompartirConUsuarioId.Value,
                        PuedeEditar = dto.PuedeEditarCompartido,
                        EstaActivo = true,
                        FechaCompartido = ahora
                    });
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                var cargada = await QueryVisibles(miId).AsNoTracking().FirstAsync(n => n.Id == entidad.Id);

                if (dto.CompartirConUsuarioId.HasValue)
                {
                    var destinoId = dto.CompartirConUsuarioId.Value;
                    var actorNombre = await ObtenerActorNombreAsync(principal, miId);
                    await _notificacionRN.NotificarCambioNotaAsync(
                        destinoId,
                        new NotaEventoTiempoRealDTO
                        {
                            Accion = "creada",
                            NotaId = cargada.Id,
                            ActorNombre = actorNombre,
                            Nota = MapConPermisos(cargada, destinoId)
                        },
                        enviarPush: true,
                        tituloPush: $"{actorNombre} te compartió",
                        cuerpoPush: cargada.Titulo);
                }

                return Result.Ok(MapConPermisos(cargada, miId));
            }
            catch
            {
                await tx.RollbackAsync();
                return Result.Fail500<NotaDTO>("Error al crear la nota.");
            }
        }

        public async Task<Result<NotaDTO>> EditarAsync(ClaimsPrincipal principal, NotaCrearEditarDTO dto)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<NotaDTO>("Usuario no autenticado.");

            if (dto.Id <= 0)
                return Result.Fail400<NotaDTO>("El Id de la nota es obligatorio.");

            if (string.IsNullOrWhiteSpace(dto.Titulo))
                return Result.Fail400<NotaDTO>("El título es obligatorio.");

            var entidad = await QueryVisibles(miId).FirstOrDefaultAsync(n => n.Id == dto.Id);
            if (entidad == null)
                return Result.Fail404<NotaDTO>("Nota no encontrada.");

            bool esMia = entidad.UsuarioCreadorId == miId;
            bool puedeEditar = esMia || entidad.NotaCompartidos
                .Any(c => c.EstaActivo && c.UsuarioDestinoId == miId && c.PuedeEditar);

            if (!puedeEditar)
                return Result.Fail403<NotaDTO>("Esta nota compartida es de solo lectura.");

            var prevDestinos = entidad.NotaCompartidos
                .Where(c => c.EstaActivo)
                .Select(c => c.UsuarioDestinoId)
                .ToHashSet();

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var ahora = FechaHelper.AhoraBolivia;
                entidad.Titulo = dto.Titulo.Trim();
                entidad.Contenido = dto.EsChecklist ? null : dto.Contenido?.Trim();
                entidad.EsChecklist = dto.EsChecklist;
                entidad.FechaActualizacion = ahora;

                if (esMia)
                {
                    entidad.EsFijada = dto.EsFijada;
                    await SincronizarCompartidosAsync(entidad, miId, dto.CompartirConUsuarioId, dto.PuedeEditarCompartido, ahora);
                }

                SincronizarItems(entidad, dto);

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                var cargada = await QueryVisibles(miId).AsNoTracking().FirstAsync(n => n.Id == entidad.Id);
                var destinosActuales = cargada.NotaCompartidos
                    .Where(c => c.EstaActivo)
                    .Select(c => c.UsuarioDestinoId)
                    .ToHashSet();
                var actorNombre = await ObtenerActorNombreAsync(principal, miId);

                foreach (var quitadoId in prevDestinos.Except(destinosActuales))
                {
                    await _notificacionRN.NotificarCambioNotaAsync(
                        quitadoId,
                        new NotaEventoTiempoRealDTO
                        {
                            Accion = "eliminada",
                            NotaId = cargada.Id,
                            ActorNombre = actorNombre
                        },
                        enviarPush: false);
                }

                if (esMia)
                {
                    foreach (var destinoId in destinosActuales)
                    {
                        bool recienCompartida = !prevDestinos.Contains(destinoId);
                        await _notificacionRN.NotificarCambioNotaAsync(
                            destinoId,
                            new NotaEventoTiempoRealDTO
                            {
                                Accion = recienCompartida ? "creada" : "actualizada",
                                NotaId = cargada.Id,
                                ActorNombre = actorNombre,
                                Nota = MapConPermisos(cargada, destinoId)
                            },
                            enviarPush: true,
                            tituloPush: recienCompartida ? $"{actorNombre} te compartió" : $"{actorNombre} actualizó una nota",
                            cuerpoPush: cargada.Titulo);
                    }
                }
                else
                {
                    await _notificacionRN.NotificarCambioNotaAsync(
                        cargada.UsuarioCreadorId,
                        new NotaEventoTiempoRealDTO
                        {
                            Accion = "actualizada",
                            NotaId = cargada.Id,
                            ActorNombre = actorNombre,
                            Nota = MapConPermisos(cargada, cargada.UsuarioCreadorId)
                        },
                        enviarPush: true,
                        tituloPush: $"{actorNombre} actualizó una nota",
                        cuerpoPush: cargada.Titulo);
                }

                return Result.Ok(MapConPermisos(cargada, miId));
            }
            catch (InvalidOperationException ex)
            {
                await tx.RollbackAsync();
                return Result.Fail400<NotaDTO>(ex.Message);
            }
            catch
            {
                await tx.RollbackAsync();
                return Result.Fail500<NotaDTO>("Error al actualizar la nota.");
            }
        }

        private async Task SincronizarCompartidosAsync(
            Notas entidad,
            int miId,
            int? compartirConId,
            bool puedeEditar,
            DateTime ahora)
        {
            foreach (var comp in entidad.NotaCompartidos.Where(c => c.EstaActivo))
            {
                if (!compartirConId.HasValue || comp.UsuarioDestinoId != compartirConId.Value)
                    comp.EstaActivo = false;
            }

            if (!compartirConId.HasValue) return;

            if (compartirConId.Value == miId)
                throw new InvalidOperationException("No puedes compartir una nota contigo mismo.");

            var destinoExiste = await _context.Usuarios
                .AnyAsync(u => u.Id == compartirConId.Value && u.EstaActivo);

            if (!destinoExiste)
                throw new InvalidOperationException("El usuario destinatario no existe o está inactivo.");

            var existente = entidad.NotaCompartidos
                .FirstOrDefault(c => c.UsuarioDestinoId == compartirConId.Value);

            if (existente != null)
            {
                existente.EstaActivo = true;
                existente.PuedeEditar = puedeEditar;
                existente.FechaCompartido = ahora;
            }
            else
            {
                _context.NotaCompartidos.Add(new NotaCompartidos
                {
                    NotaId = entidad.Id,
                    UsuarioDestinoId = compartirConId.Value,
                    PuedeEditar = puedeEditar,
                    EstaActivo = true,
                    FechaCompartido = ahora
                });
            }
        }

        private void SincronizarItems(Notas entidad, NotaCrearEditarDTO dto)
        {
            if (!dto.EsChecklist)
            {
                foreach (var item in entidad.NotaItems.Where(i => i.EstaActivo))
                    item.EstaActivo = false;
                return;
            }

            var itemsValidos = dto.Items.Where(i => !string.IsNullOrWhiteSpace(i.Texto)).ToList();
            var idsConservados = itemsValidos.Where(i => i.Id > 0).Select(i => i.Id).ToHashSet();

            foreach (var existente in entidad.NotaItems.Where(i => i.EstaActivo && !idsConservados.Contains(i.Id)))
                existente.EstaActivo = false;

            int orden = 1;
            foreach (var itemDto in itemsValidos)
            {
                var existente = itemDto.Id > 0
                    ? entidad.NotaItems.FirstOrDefault(i => i.Id == itemDto.Id)
                    : null;

                if (existente != null)
                {
                    existente.Texto = itemDto.Texto.Trim();
                    existente.Completado = itemDto.Completado;
                    existente.Orden = orden++;
                    existente.EstaActivo = true;
                }
                else
                {
                    _context.NotaItems.Add(new NotaItems
                    {
                        NotaId = entidad.Id,
                        Texto = itemDto.Texto.Trim(),
                        Completado = itemDto.Completado,
                        Orden = orden++,
                        EstaActivo = true
                    });
                }
            }
        }

        public async Task<Result<NotaDTO>> AccionRapidaAsync(ClaimsPrincipal principal, NotaAccionRapidaDTO dto)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<NotaDTO>("Usuario no autenticado.");

            bool tieneTexto = !string.IsNullOrWhiteSpace(dto.NuevoItemTexto);
            bool tieneToggleItem = dto.ToggleItemId.HasValue && dto.ToggleItemId.Value > 0;

            if (!dto.ToggleFijar && !dto.ToggleArchivar && !tieneToggleItem && !tieneTexto)
                return Result.Fail400<NotaDTO>("Debe indicar al menos una acción rápida (ToggleFijar, ToggleArchivar, ToggleItemId o NuevoItemTexto).");

            int notaId = dto.NotaId;
            if (notaId <= 0 && tieneToggleItem)
            {
                notaId = await _context.NotaItems
                    .Where(i => i.Id == dto.ToggleItemId!.Value && i.EstaActivo)
                    .Select(i => i.NotaId)
                    .FirstOrDefaultAsync();
            }

            if (notaId <= 0)
                return Result.Fail400<NotaDTO>("NotaId inválido.");

            var entidad = await QueryVisibles(miId).FirstOrDefaultAsync(n => n.Id == notaId);
            if (entidad == null)
                return Result.Fail404<NotaDTO>("Nota no encontrada o sin acceso.");

            bool esMia = entidad.UsuarioCreadorId == miId;
            bool puedeEditar = esMia || entidad.NotaCompartidos
                .Any(c => c.EstaActivo && c.UsuarioDestinoId == miId && c.PuedeEditar);

            if (dto.ToggleFijar)
            {
                if (!esMia)
                    return Result.Fail403<NotaDTO>("Solo el creador puede fijar o desfijar la nota.");

                entidad.EsFijada = !entidad.EsFijada;
            }

            if (dto.ToggleArchivar)
            {
                if (!esMia)
                    return Result.Fail403<NotaDTO>("Solo el creador puede concluir o restaurar la nota.");

                if (entidad.FechaArchivado.HasValue)
                {
                    entidad.FechaArchivado = null;
                }
                else
                {
                    entidad.FechaArchivado = FechaHelper.AhoraBolivia;
                    entidad.EsFijada = false;
                }
            }

            if (tieneToggleItem)
            {
                if (!puedeEditar)
                    return Result.Fail403<NotaDTO>("No tienes permiso para modificar ítems de esta nota.");

                var item = entidad.NotaItems.FirstOrDefault(i => i.Id == dto.ToggleItemId!.Value && i.EstaActivo);
                if (item == null)
                    return Result.Fail404<NotaDTO>("Ítem no encontrado en esta nota.");

                item.Completado = !item.Completado;
            }

            if (tieneTexto)
            {
                if (!puedeEditar)
                    return Result.Fail403<NotaDTO>("No tienes permiso para agregar ítems a esta nota.");

                var maxOrden = entidad.NotaItems.Where(i => i.EstaActivo).Select(i => (int?)i.Orden).Max() ?? 0;
                _context.NotaItems.Add(new NotaItems
                {
                    NotaId = entidad.Id,
                    Texto = dto.NuevoItemTexto!.Trim(),
                    Completado = false,
                    Orden = maxOrden + 1,
                    EstaActivo = true
                });
                entidad.EsChecklist = true;
            }

            entidad.FechaActualizacion = FechaHelper.AhoraBolivia;
            await _context.SaveChangesAsync();

            var cargada = await QueryVisibles(miId).AsNoTracking().FirstAsync(n => n.Id == entidad.Id);

            if (tieneTexto || tieneToggleItem || dto.ToggleArchivar)
            {
                var destinatariosNotificar = esMia
                    ? cargada.NotaCompartidos.Where(c => c.EstaActivo).Select(c => c.UsuarioDestinoId).ToList()
                    : new List<int> { cargada.UsuarioCreadorId };

                if (destinatariosNotificar.Count > 0)
                {
                    var actorNombre = await ObtenerActorNombreAsync(principal, miId);
                    var textoNuevo = dto.NuevoItemTexto?.Trim();

                    foreach (var destinoId in destinatariosNotificar)
                    {
                        await _notificacionRN.NotificarCambioNotaAsync(
                            destinoId,
                            new NotaEventoTiempoRealDTO
                            {
                                Accion = "actualizada",
                                NotaId = cargada.Id,
                                ActorNombre = actorNombre,
                                Nota = MapConPermisos(cargada, destinoId)
                            },
                            enviarPush: tieneTexto,
                            tituloPush: tieneTexto ? $"{actorNombre} agregó a \"{cargada.Titulo}\"" : null,
                            cuerpoPush: textoNuevo);
                    }
                }
            }

            return Result.Ok(MapConPermisos(cargada, miId));
        }

        public async Task<Result<object>> DarDeBajaAsync(ClaimsPrincipal principal, int id)
        {
            if (!TryGetUserId(principal, out int miId))
                return Result.Fail401<object>("Usuario no autenticado.");

            var entidad = await QueryVisibles(miId)
                .FirstOrDefaultAsync(n => n.Id == id && n.UsuarioCreadorId == miId);

            if (entidad == null)
                return Result.Fail404<object>("Nota no encontrada o solo el creador puede eliminarla.");

            var destinos = entidad.NotaCompartidos
                .Where(c => c.EstaActivo)
                .Select(c => c.UsuarioDestinoId)
                .ToList();

            var actorNombre = destinos.Count > 0
                ? await ObtenerActorNombreAsync(principal, miId)
                : string.Empty;

            if (!entidad.FechaArchivado.HasValue)
            {
                var ahora = FechaHelper.AhoraBolivia;
                entidad.FechaArchivado = ahora;
                entidad.EsFijada = false;
                entidad.FechaActualizacion = ahora;
                await _context.SaveChangesAsync();

                foreach (var destinoId in destinos)
                {
                    await _notificacionRN.NotificarCambioNotaAsync(
                        destinoId,
                        new NotaEventoTiempoRealDTO
                        {
                            Accion = "actualizada",
                            NotaId = entidad.Id,
                            ActorNombre = actorNombre,
                            Nota = MapConPermisos(entidad, destinoId)
                        },
                        enviarPush: false);
                }

                return Result.Ok("Nota concluida y movida al historial (30 días).");
            }

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.NotaItems
                    .Where(i => i.NotaId == entidad.Id)
                    .ExecuteDeleteAsync();

                await _context.NotaCompartidos
                    .Where(c => c.NotaId == entidad.Id)
                    .ExecuteDeleteAsync();

                await _context.Notas
                    .Where(n => n.Id == entidad.Id)
                    .ExecuteDeleteAsync();

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                return Result.Fail500<object>("Error al eliminar definitivamente la nota.");
            }

            foreach (var destinoId in destinos)
            {
                await _notificacionRN.NotificarCambioNotaAsync(
                    destinoId,
                    new NotaEventoTiempoRealDTO
                    {
                        Accion = "eliminada",
                        NotaId = entidad.Id,
                        ActorNombre = actorNombre
                    },
                    enviarPush: false);
            }

            return Result.Ok("Nota eliminada definitivamente.");
        }
    }
}
