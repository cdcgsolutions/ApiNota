using API1.Models;
using AutoMapper;
using Fido2NetLib;
using System.ComponentModel.DataAnnotations;

namespace API1.DTOs.app
{
    public class BiometriaRegistrarOpcionesDTO
    {
        [MaxLength(100)]
        public string? NombreDispositivo { get; set; }
    }

    public class BiometriaRegistrarConfirmarDTO
    {
        [MaxLength(100)]
        public string? NombreDispositivo { get; set; }

        [Required]
        public AuthenticatorAttestationRawResponse AttestationResponse { get; set; } = null!;
    }

    public class BiometriaLoginOpcionesDTO
    {
        public string? NombreUsuario { get; set; }
    }

    public class BiometriaLoginOpcionesResponseDTO
    {
        public string ChallengeKey { get; set; } = string.Empty;
        public AssertionOptions Options { get; set; } = null!;
    }

    public class BiometriaLoginConfirmarDTO
    {
        [Required]
        public string ChallengeKey { get; set; } = string.Empty;

        [Required]
        public AuthenticatorAssertionRawResponse AssertionResponse { get; set; } = null!;
    }

    public class DispositivoBiometricoDTO
    {
        public int Id { get; set; }
        public string? NombreDispositivo { get; set; }
        public bool EstaActivo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime? UltimoUso { get; set; }
    }

    public class BiometriaMap : Profile
    {
        public BiometriaMap()
        {
            CreateMap<UsuarioCredencialesBiometricas, DispositivoBiometricoDTO>();
        }
    }
}
