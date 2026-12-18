using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("UsuarioCreadorId", "EstaActivo", "EsFijada", "FechaCreacion", Name = "IX_Notas_Creador_Activas", IsDescending = new[] { false, false, true, true })]
public partial class Notas
{
    [Key]
    public int Id { get; set; }

    [StringLength(150)]
    public string Titulo { get; set; } = null!;

    public string? Contenido { get; set; }

    public bool EsChecklist { get; set; }

    public bool EsFijada { get; set; }

    public int UsuarioCreadorId { get; set; }

    public bool EstaActivo { get; set; }

    [Precision(0)]
    public DateTime FechaCreacion { get; set; }

    [Precision(0)]
    public DateTime? FechaActualizacion { get; set; }

    [Precision(0)]
    public DateTime? FechaArchivado { get; set; }

    [InverseProperty("Nota")]
    public virtual ICollection<NotaCompartidos> NotaCompartidos { get; set; } = new List<NotaCompartidos>();

    [InverseProperty("Nota")]
    public virtual ICollection<NotaItems> NotaItems { get; set; } = new List<NotaItems>();

    [ForeignKey("UsuarioCreadorId")]
    [InverseProperty("Notas")]
    public virtual Usuarios UsuarioCreador { get; set; } = null!;
}
