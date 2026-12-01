using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;

namespace SchoolTransport.Infrastructure.Persistence.Configurations;

public class MotoristaConfiguration : AggregateConfiguration<Motorista>
{
    protected override void ConfigurarEntidade(EntityTypeBuilder<Motorista> builder)
    {
        builder.ToTable("Motoristas");
        builder.Property(x => x.Nome).HasMaxLength(LimitesDeCampo.Nome).IsRequired();
        builder.Property(x => x.Cnh).HasMaxLength(LimitesDeCampo.Cnh).IsRequired();
        builder.Property(x => x.Telefone).HasMaxLength(LimitesDeCampo.Telefone).IsRequired();
        builder.HasIndex(x => x.UsuarioId).IsUnique();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Ajudantes)
            .WithOne()
            .HasForeignKey(x => x.MotoristaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Ajudantes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class AjudanteConfiguration : IEntityTypeConfiguration<Ajudante>
{
    public void Configure(EntityTypeBuilder<Ajudante> builder)
    {
        builder.ToTable("Ajudantes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Nome).HasMaxLength(LimitesDeCampo.Nome).IsRequired();
        builder.Property(x => x.Telefone).HasMaxLength(LimitesDeCampo.Telefone).IsRequired();
        builder.Ignore(x => x.PossuiAcesso);
        builder.HasIndex(x => x.UsuarioId).IsUnique().HasFilter("[UsuarioId] IS NOT NULL");

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
