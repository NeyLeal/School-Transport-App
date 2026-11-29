using Microsoft.EntityFrameworkCore;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.Infrastructure.Persistence.Repositories;

public class VinculoTempoRealRepository(SchoolTransportDbContext context) : IVinculoTempoRealRepository
{
    public async Task<VinculoTempoReal?> ObterAsync(Guid usuarioId, PerfilUsuario perfil, CancellationToken cancellationToken = default)
    {
        switch (perfil)
        {
            case PerfilUsuario.Motorista:
                {
                    var motoristaId = await context.Motoristas
                        .AsNoTracking()
                        .Where(m => m.UsuarioId == usuarioId
                            && context.Usuarios.Any(u => u.Id == usuarioId && u.Ativo && u.Perfil == perfil))
                        .Select(m => (Guid?)m.Id)
                        .FirstOrDefaultAsync(cancellationToken);

                    return motoristaId is null ? null : new VinculoTempoReal(motoristaId, null, []);
                }
            case PerfilUsuario.Ajudante:
                {
                    var motoristaId = await context.Ajudantes
                        .AsNoTracking()
                        .Where(a => a.UsuarioId == usuarioId
                            && context.Usuarios.Any(u => u.Id == usuarioId && u.Ativo && u.Perfil == perfil))
                        .Select(a => (Guid?)a.MotoristaId)
                        .FirstOrDefaultAsync(cancellationToken);

                    return motoristaId is null ? null : new VinculoTempoReal(motoristaId, null, []);
                }
            case PerfilUsuario.Responsavel:
                {
                    var responsavel = await context.Responsaveis
                        .AsNoTracking()
                        .Where(r => r.UsuarioId == usuarioId
                            && context.Usuarios.Any(u => u.Id == usuarioId && u.Ativo && u.Perfil == perfil))
                        .Select(r => new
                        {
                            r.Id,
                            AlunoIds = context.Alunos
                                .Where(a => a.Ativo && a.Responsaveis.Any(v => v.ResponsavelId == r.Id))
                                .Select(a => a.Id)
                                .ToList()
                        })
                        .FirstOrDefaultAsync(cancellationToken);

                    return responsavel is null ? null : new VinculoTempoReal(null, responsavel.Id, responsavel.AlunoIds);
                }
            default:
                return null;
        }
    }
}
