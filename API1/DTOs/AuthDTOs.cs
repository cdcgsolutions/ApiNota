using System.ComponentModel.DataAnnotations;

namespace API1.DTOs
{
    public class LoginRequestDTO
    {
        [Required(ErrorMessage = "El nombre de usuario es requerido.")]
        public string UserName { get; set; } = string.Empty;

        [Required(ErrorMessage = "La contraseña es requerida.")]
        public string Password { get; set; } = string.Empty;
    }

    public class AuthResponseDTO
    {
        public string Token { get; set; } = string.Empty;
        public int UsuarioId { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;
        public bool TieneHuellaActiva { get; set; }
        public DateTime ExpiresAt { get; set; }
    }

    public class UserProfileDTO
    {
        public int Id { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;
        public bool TieneHuellaActiva { get; set; }
        public bool TieneNotificacionesActivas { get; set; }
        public List<UsuarioSimpleDTO> Destinatarios { get; set; } = new();
    }

    public class UsuarioSimpleDTO
    {
        public int Id { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
    }
}
