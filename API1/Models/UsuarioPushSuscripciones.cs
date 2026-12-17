using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("UsuarioId", "EstaActivo", Name = "IX_PushSuscripciones_Usuario")]
public partial class UsuarioPushSuscripciones
{
    [Key]
    public int Id { get; set; }

    public int UsuarioId { get; set; }

    [StringLength(1000)]
    public string Endpoint { get; set; } = null!;

    [StringLength(255)]
    public string P256dh { get; set; } = null!;

    [StringLength(255)]
    public string Auth { get; set; } = null!;

    [StringLength(100)]
    public string? NombreDispositivo { get; set; }

    public bool EstaActivo { get; set; }

    [Precision(0)]
    public DateTime FechaCreacion { get; set; }

    [Precision(0)]
    public DateTime? UltimoEnvio { get; set; }

    [ForeignKey("UsuarioId")]
    [InverseProperty("UsuarioPushSuscripciones")]
    public virtual Usuarios Usuario { get; set; } = null!;
}
