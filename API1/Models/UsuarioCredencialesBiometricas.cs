using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("UsuarioId", "EstaActivo", Name = "IX_CredencialesBiometricas_Usuario")]
[Index("CredentialId", Name = "UQ_CredBio_CredentialId", IsUnique = true)]
public partial class UsuarioCredencialesBiometricas
{
    [Key]
    public int Id { get; set; }

    public int UsuarioId { get; set; }

    public string CredentialId { get; set; } = null!;

    public byte[] PublicKey { get; set; } = null!;

    public long SignCount { get; set; }

    [StringLength(100)]
    public string? NombreDispositivo { get; set; }

    public bool EstaActivo { get; set; }

    [Precision(0)]
    public DateTime FechaCreacion { get; set; }

    [Precision(0)]
    public DateTime? UltimoUso { get; set; }

    [ForeignKey("UsuarioId")]
    [InverseProperty("UsuarioCredencialesBiometricas")]
    public virtual Usuarios Usuario { get; set; } = null!;
}
