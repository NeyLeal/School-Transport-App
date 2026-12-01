using Microsoft.AspNetCore.SignalR;
using SchoolTransport.API.Hubs;
using SchoolTransport.Application.Common;

namespace SchoolTransport.API.Services;

public class RegistroConexoesViagens(IHubContext<ViagensHub> hub, ILogger<RegistroConexoesViagens> logger) : IControleConexoesTempoReal
{
    private readonly Lock _trava = new();
    private readonly Dictionary<Guid, Dictionary<string, HubCallerContext>> _conexoes = [];

    public int TotalUsuarios
    {
        get
        {
            lock (_trava)
                return _conexoes.Count;
        }
    }

    public void Registrar(Guid usuarioId, HubCallerContext contexto)
    {
        lock (_trava)
        {
            if (!_conexoes.TryGetValue(usuarioId, out var doUsuario))
            {
                doUsuario = [];
                _conexoes[usuarioId] = doUsuario;
            }

            doUsuario[contexto.ConnectionId] = contexto;
        }
    }

    public void Remover(Guid usuarioId, string connectionId)
    {
        lock (_trava)
        {
            if (!_conexoes.TryGetValue(usuarioId, out var doUsuario))
                return;

            doUsuario.Remove(connectionId);

            if (doUsuario.Count == 0)
                _conexoes.Remove(usuarioId);
        }
    }

    public Task EncerrarConexoesDoUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default)
    {
        foreach (var contexto in Copiar(usuarioId))
        {
            try
            {
                contexto.Abort();
                logger.LogInformation("Conexão {ConexaoId} do usuário {UsuarioId} encerrada por perda de vínculo", contexto.ConnectionId, usuarioId);
            }
            catch (Exception ex)
            {
                logger.LogWarning("Falha ao encerrar a conexão {ConexaoId} do usuário {UsuarioId}. Falha={Falha}", contexto.ConnectionId, usuarioId, DescricaoDeFalha.De(ex));
            }
        }

        return Task.CompletedTask;
    }

    public async Task RemoverAlunoDosGruposAsync(Guid usuarioId, Guid alunoId, CancellationToken cancellationToken = default)
    {
        foreach (var contexto in Copiar(usuarioId))
        {
            try
            {
                await hub.Groups.RemoveFromGroupAsync(contexto.ConnectionId, ViagensHub.GrupoAluno(alunoId), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Falha ao retirar a conexão {ConexaoId} do grupo do aluno {AlunoId}. Falha={Falha}", contexto.ConnectionId, alunoId, DescricaoDeFalha.De(ex));
                contexto.Abort();
            }
        }
    }

    private List<HubCallerContext> Copiar(Guid usuarioId)
    {
        lock (_trava)
            return _conexoes.TryGetValue(usuarioId, out var doUsuario) ? [.. doUsuario.Values] : [];
    }
}
