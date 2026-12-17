using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("NotaId", "EstaActivo", "Orden", Name = "IX_NotaItems_NotaId")]
public partial class NotaItems
{
    [Key]
    public int Id { get; set; }

    public int NotaId { get; set; }

    [StringLength(250)]
    public string Texto { get; set; } = null!;

    public bool Completado { get; set; }

    public int Orden { get; set; }

    public bool EstaActivo { get; set; }

    [ForeignKey("NotaId")]
    [InverseProperty("NotaItems")]
    public virtual Notas Nota { get; set; } = null!;
}
