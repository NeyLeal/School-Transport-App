using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SchoolTransport.API.Services;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Enums;
using SchoolTransport.Infrastructure.Security;

namespace SchoolTransport.API.Hubs;

[Authorize]
public class ViagensHub(
    AutorizacaoTempoRealService autorizacao,
    RegistroConexoesViagens registro,
    ILogger<ViagensHub> logger) : Hub
{
    public static string GrupoMotorista(Guid motoristaId) => $"motorista:{motoristaId}";
    public static string GrupoAluno(Guid alunoId) => $"aluno:{alunoId}";

    public override async Task OnConnectedAsync()
    {
        var usuario = Context.User;

        if (!Guid.TryParse(usuario?.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            Recusar(null);
            return;
        }

        registro.Registrar(usuarioId, Context);

        if (!Enum.TryParse<PerfilUsuario>(usuario!.FindFirstValue(ClaimTypes.Role), out var perfil)
            || !Enum.IsDefined(perfil))
        {
            Recusar(usuarioId);
            return;
        }

        var acesso = await autorizacao.AutorizarAsync(
            usuarioId,
            perfil,
            ObterGuid(usuario, ClaimsPersonalizadas.MotoristaId),
            ObterGuid(usuario, ClaimsPersonalizadas.ResponsavelId),
            Context.ConnectionAborted);

        if (acesso is null)
        {
            Recusar(usuarioId);
            return;
        }

        if (acesso.MotoristaId is { } motoristaId)
            await Groups.AddToGroupAsync(Context.ConnectionId, GrupoMotorista(motoristaId), Context.ConnectionAborted);

        foreach (var alunoId in acesso.AlunoIds)
            await Groups.AddToGroupAsync(Context.ConnectionId, GrupoAluno(alunoId), Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Guid.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            registro.Remover(usuarioId, Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }

    private void Recusar(Guid? usuarioId)
    {
        if (usuarioId is { } id)
            registro.Remover(id, Context.ConnectionId);

        logger.LogWarning("Conexão {ConexaoId} ao hub recusada. Usuário {UsuarioId}", Context.ConnectionId, usuarioId);
        Context.Abort();
    }

    private static Guid? ObterGuid(ClaimsPrincipal usuario, string claim) =>
        Guid.TryParse(usuario.FindFirstValue(claim), out var valor) ? valor : null;
}
