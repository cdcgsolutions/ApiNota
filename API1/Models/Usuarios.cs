using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("NombreUsuario", Name = "UQ_Usuarios_NombreUsuario", IsUnique = true)]
public partial class Usuarios
{
    [Key]
    public int Id { get; set; }

    [StringLength(50)]
    public string NombreUsuario { get; set; } = null!;

    [StringLength(100)]
    public string Nombre { get; set; } = null!;

    [StringLength(255)]
    public string PasswordHash { get; set; } = null!;

    [StringLength(20)]
    public string Rol { get; set; } = null!;

    public bool EstaActivo { get; set; }

    [Precision(0)]
    public DateTime FechaCreacion { get; set; }

    [InverseProperty("UsuarioDestino")]
    public virtual ICollection<NotaCompartidos> NotaCompartidos { get; set; } = new List<NotaCompartidos>();

    [InverseProperty("UsuarioCreador")]
    public virtual ICollection<Notas> Notas { get; set; } = new List<Notas>();

    [InverseProperty("Usuario")]
    public virtual ICollection<UsuarioCredencialesBiometricas> UsuarioCredencialesBiometricas { get; set; } = new List<UsuarioCredencialesBiometricas>();

    [InverseProperty("Usuario")]
    public virtual ICollection<UsuarioPushSuscripciones> UsuarioPushSuscripciones { get; set; } = new List<UsuarioPushSuscripciones>();
}
