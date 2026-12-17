using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API1.Models;

[Index("UsuarioDestinoId", "EstaActivo", Name = "IX_NotaCompartidos_Destino")]
[Index("NotaId", "UsuarioDestinoId", Name = "UQ_NotaCompartidos_Nota_Usuario", IsUnique = true)]
public partial class NotaCompartidos
{
    [Key]
    public int Id { get; set; }

    public int NotaId { get; set; }

    public int UsuarioDestinoId { get; set; }

    public bool PuedeEditar { get; set; }

    public bool EstaActivo { get; set; }

    [Precision(0)]
    public DateTime FechaCompartido { get; set; }

    [ForeignKey("NotaId")]
    [InverseProperty("NotaCompartidos")]
    public virtual Notas Nota { get; set; } = null!;

    [ForeignKey("UsuarioDestinoId")]
    [InverseProperty("NotaCompartidos")]
    public virtual Usuarios UsuarioDestino { get; set; } = null!;
}
