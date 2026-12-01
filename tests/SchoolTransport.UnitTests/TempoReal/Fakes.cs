using System.Security.Claims;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SchoolTransport.API.Hubs;
using SchoolTransport.API.Services;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests.TempoReal;

internal class VinculosFake : IVinculoTempoRealRepository
{
    public Func<Guid, PerfilUsuario, VinculoTempoReal?> Resposta { get; set; } = (_, _) => null;
    public int Consultas { get; private set; }

    public Task<VinculoTempoReal?> ObterAsync(Guid usuarioId, PerfilUsuario perfil, CancellationToken cancellationToken = default)
    {
        Consultas++;
        return Task.FromResult(Resposta(usuarioId, perfil));
    }
}

internal class GruposFake : IGroupManager
{
    private readonly object _trava = new();
    private readonly Dictionary<string, HashSet<string>> _membros = [];

    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
        lock (_trava)
        {
            if (!_membros.TryGetValue(groupName, out var conexoes))
                _membros[groupName] = conexoes = [];

            conexoes.Add(connectionId);
        }

        return Task.CompletedTask;
    }

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
        lock (_trava)
        {
            if (_membros.TryGetValue(groupName, out var conexoes))
                conexoes.Remove(connectionId);
        }

        return Task.CompletedTask;
    }

    public bool Contem(string connectionId, string grupo)
    {
        lock (_trava)
            return _membros.TryGetValue(grupo, out var conexoes) && conexoes.Contains(connectionId);
    }

    public bool TemAlgumGrupo(string connectionId)
    {
        lock (_trava)
            return _membros.Values.Any(c => c.Contains(connectionId));
    }

    public IReadOnlyList<string> Destinatarios(string grupo, Func<string, bool> aindaConectada)
    {
        lock (_trava)
            return _membros.TryGetValue(grupo, out var conexoes) ? conexoes.Where(aindaConectada).ToList() : [];
    }
}

internal class ContextoFake : HubCallerContext
{
    private readonly ClaimsPrincipal? _usuario;
    private readonly CancellationTokenSource _abortada = new();

    public ContextoFake(ClaimsPrincipal? usuario)
    {
        _usuario = usuario;
        ConnectionId = Guid.NewGuid().ToString("N");
    }

    public override string ConnectionId { get; }
    public override string? UserIdentifier => _usuario?.FindFirstValue(ClaimTypes.NameIdentifier);
    public override ClaimsPrincipal? User => _usuario;
    public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
    public override IFeatureCollection Features { get; } = new FeatureCollection();
    public override CancellationToken ConnectionAborted => _abortada.Token;
    public int Abortos { get; private set; }
    public bool Abortada => Abortos > 0;

    public override void Abort()
    {
        Abortos++;
        _abortada.Cancel();
    }
}

internal class HubContextFake(IGroupManager grupos) : IHubContext<ViagensHub>
{
    public IHubClients Clients => throw new NotSupportedException();
    public IGroupManager Groups { get; } = grupos;
}

internal class LogCapturado<T> : ILogger<T>
{
    public List<string> Mensagens { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Mensagens.Add(formatter(state, exception) + exception);
}

internal static class Cenario
{
    public static ClaimsPrincipal Usuario(
        Guid? usuarioId,
        string? perfil,
        Guid? motoristaId = null,
        Guid? responsavelId = null,
        string nome = "Nome Pessoal",
        string email = "pessoa@exemplo.com")
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, nome),
            new(ClaimTypes.Email, email)
        };

        if (usuarioId is { } id)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, id.ToString()));

        if (perfil is not null)
            claims.Add(new Claim(ClaimTypes.Role, perfil));

        if (motoristaId is { } motorista)
            claims.Add(new Claim("motorista_id", motorista.ToString()));

        if (responsavelId is { } responsavel)
            claims.Add(new Claim("responsavel_id", responsavel.ToString()));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "teste"));
    }

    public static (ViagensHub Hub, ContextoFake Contexto) CriarHub(
        ClaimsPrincipal? usuario,
        VinculosFake vinculos,
        GruposFake grupos,
        RegistroConexoesViagens registro,
        ILogger<ViagensHub>? logger = null)
    {
        var contexto = new ContextoFake(usuario);
        var hub = new ViagensHub(
            new AutorizacaoTempoRealService(vinculos),
            registro,
            logger ?? new LogCapturado<ViagensHub>())
        {
            Context = contexto,
            Groups = grupos
        };

        return (hub, contexto);
    }

    public static RegistroConexoesViagens CriarRegistro(GruposFake grupos, ILogger<RegistroConexoesViagens>? logger = null) =>
        new(new HubContextFake(grupos), logger ?? new LogCapturado<RegistroConexoesViagens>());
}
