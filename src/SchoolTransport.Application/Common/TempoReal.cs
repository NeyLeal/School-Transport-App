using SchoolTransport.Domain.Enums;

namespace SchoolTransport.Application.Common;

public record VinculoTempoReal(Guid? MotoristaId, Guid? ResponsavelId, IReadOnlyList<Guid> AlunoIds);

public record AcessoTempoReal(Guid? MotoristaId, IReadOnlyList<Guid> AlunoIds);

public interface IVinculoTempoRealRepository
{
    Task<VinculoTempoReal?> ObterAsync(Guid usuarioId, PerfilUsuario perfil, CancellationToken cancellationToken = default);
}

public interface IControleConexoesTempoReal
{
    Task EncerrarConexoesDoUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default);
    Task RemoverAlunoDosGruposAsync(Guid usuarioId, Guid alunoId, CancellationToken cancellationToken = default);
}

public class ControleConexoesTempoRealNulo : IControleConexoesTempoReal
{
    public Task EncerrarConexoesDoUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RemoverAlunoDosGruposAsync(Guid usuarioId, Guid alunoId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public class AutorizacaoTempoRealService(IVinculoTempoRealRepository vinculos)
{
    public async Task<AcessoTempoReal?> AutorizarAsync(
        Guid usuarioId,
        PerfilUsuario perfil,
        Guid? motoristaIdDoToken,
        Guid? responsavelIdDoToken,
        CancellationToken cancellationToken = default)
    {
        if (perfil is not (PerfilUsuario.Motorista or PerfilUsuario.Ajudante or PerfilUsuario.Responsavel))
            return null;

        var vinculo = await vinculos.ObterAsync(usuarioId, perfil, cancellationToken);

        if (vinculo is null)
            return null;

        if (perfil == PerfilUsuario.Responsavel)
            return vinculo.ResponsavelId is { } responsavelId && responsavelIdDoToken == responsavelId
                ? new AcessoTempoReal(null, vinculo.AlunoIds)
                : null;

        return vinculo.MotoristaId is { } motoristaId && motoristaIdDoToken == motoristaId
            ? new AcessoTempoReal(motoristaId, [])
            : null;
    }
}
