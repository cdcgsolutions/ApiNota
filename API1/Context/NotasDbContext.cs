using System;
using System.Collections.Generic;
using API1.Models;
using Microsoft.EntityFrameworkCore;

namespace API1.Context;

public partial class NotasDbContext : DbContext
{
    public NotasDbContext(DbContextOptions<NotasDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<NotaCompartidos> NotaCompartidos { get; set; }

    public virtual DbSet<NotaItems> NotaItems { get; set; }

    public virtual DbSet<Notas> Notas { get; set; }

    public virtual DbSet<UsuarioCredencialesBiometricas> UsuarioCredencialesBiometricas { get; set; }

    public virtual DbSet<UsuarioPushSuscripciones> UsuarioPushSuscripciones { get; set; }

    public virtual DbSet<Usuarios> Usuarios { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotaCompartidos>(entity =>
        {
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_NotaCompartidos_EstaActivo");
            entity.Property(e => e.FechaCompartido).HasDefaultValueSql("(sysdatetime())", "DF_NotaCompartidos_Fecha");
            entity.Property(e => e.PuedeEditar).HasDefaultValue(true, "DF_NotaCompartidos_PuedeEditar");

            entity.HasOne(d => d.Nota).WithMany(p => p.NotaCompartidos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_NotaCompartidos_Notas");

            entity.HasOne(d => d.UsuarioDestino).WithMany(p => p.NotaCompartidos)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_NotaCompartidos_Usuarios");
        });

        modelBuilder.Entity<NotaItems>(entity =>
        {
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_NotaItems_EstaActivo");

            entity.HasOne(d => d.Nota).WithMany(p => p.NotaItems)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_NotaItems_Notas");
        });

        modelBuilder.Entity<Notas>(entity =>
        {
            entity.Property(e => e.EsChecklist).HasDefaultValue(true, "DF_Notas_EsChecklist");
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_Notas_EstaActivo");
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("(sysdatetime())", "DF_Notas_FechaCreacion");

            entity.HasOne(d => d.UsuarioCreador).WithMany(p => p.Notas)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Notas_Usuarios");
        });

        modelBuilder.Entity<UsuarioCredencialesBiometricas>(entity =>
        {
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_CredBio_EstaActivo");
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("(sysdatetime())", "DF_CredBio_FechaCreacion");

            entity.HasOne(d => d.Usuario).WithMany(p => p.UsuarioCredencialesBiometricas)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CredBio_Usuarios");
        });

        modelBuilder.Entity<UsuarioPushSuscripciones>(entity =>
        {
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_PushSus_EstaActivo");
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("(sysdatetime())", "DF_PushSus_FechaCreacion");

            entity.HasOne(d => d.Usuario).WithMany(p => p.UsuarioPushSuscripciones)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PushSus_Usuarios");
        });

        modelBuilder.Entity<Usuarios>(entity =>
        {
            entity.Property(e => e.EstaActivo).HasDefaultValue(true, "DF_Usuarios_EstaActivo");
            entity.Property(e => e.FechaCreacion).HasDefaultValueSql("(sysdatetime())", "DF_Usuarios_FechaCreacion");
            entity.Property(e => e.Rol).HasDefaultValue("Usuario", "DF_Usuarios_Rol");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
