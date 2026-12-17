using API1.Models;
using AutoMapper;
using System.ComponentModel.DataAnnotations;

namespace API1.DTOs.app
{
    public class PushSuscribirDTO
    {
        [Required(ErrorMessage = "El endpoint de suscripción es obligatorio.")]
        [MaxLength(1000)]
        public string Endpoint { get; set; } = string.Empty;

        [Required(ErrorMessage = "La clave P256dh es obligatoria.")]
        [MaxLength(255)]
        public string P256dh { get; set; } = string.Empty;

        [Required(ErrorMessage = "La clave Auth es obligatoria.")]
        [MaxLength(255)]
        public string Auth { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? NombreDispositivo { get; set; }
    }

    public class DispositivoPushDTO
    {
        public int Id { get; set; }
        public string? NombreDispositivo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime? UltimoEnvio { get; set; }
    }

    public class VapidKeyResponseDTO
    {
        public string PublicKey { get; set; } = string.Empty;
        public bool Habilitado { get; set; }
    }

    public class NotaEventoTiempoRealDTO
    {
        public string Accion { get; set; } = "actualizada";
        public int NotaId { get; set; }
        public string ActorNombre { get; set; } = string.Empty;
        public NotaDTO? Nota { get; set; }
    }

    public class NotificacionProfile : Profile
    {
        public NotificacionProfile()
        {
            CreateMap<UsuarioPushSuscripciones, DispositivoPushDTO>();
        }
    }
}
