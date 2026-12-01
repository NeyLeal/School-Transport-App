using System.Net;
using System.Text;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;
using Microsoft.Extensions.Logging;
using SchoolTransport.Application.Common;
using SchoolTransport.Application.Notificacoes;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Infrastructure.Servicos;

namespace SchoolTransport.UnitTests.Logs;

public class NotificadoresLogTests
{
    private static Notificacao Criar(Guid? usuarioId) =>
        new(usuarioId, Sentinelas.Nome, Sentinelas.Telefone, Sentinelas.Email, Sentinelas.Titulo, Sentinelas.Mensagem);

    [Fact]
    public async Task LogNotificador_com_usuario_deve_logar_so_o_id()
    {
        var log = new LogDeTeste<LogNotificador>();
        var usuarioId = Guid.NewGuid();

        await new LogNotificador(log).EnviarAsync(Criar(usuarioId));

        Sentinelas.NaoContem(log.Entradas);
        Assert.Contains(usuarioId.ToString(), Assert.Single(log.Entradas).Texto);
    }

    [Fact]
    public async Task LogNotificador_sem_usuario_nao_deve_lancar_nem_expor_o_nome()
    {
        var log = new LogDeTeste<LogNotificador>();

        await new LogNotificador(log).EnviarAsync(Criar(null));

        Sentinelas.NaoContem(log.Entradas);
    }

    [Fact]
    public async Task LogNotificador_com_campos_nulos_nao_deve_lancar()
    {
        var log = new LogDeTeste<LogNotificador>();

        await new LogNotificador(log).EnviarAsync(new Notificacao(null, null!, null!, null!, null!, null!));

        Assert.Single(log.Entradas);
    }

    [Fact]
    public async Task Fcm_sem_acesso_ao_app_nao_deve_logar_dados_pessoais()
    {
        var log = new LogDeTeste<FcmNotificador>();
        var notificador = new FcmNotificador(null!, new DispositivosFalso(), log);

        await notificador.EnviarAsync(Criar(null));

        Sentinelas.NaoContem(log.Entradas);
    }

    [Fact]
    public async Task Fcm_sem_aparelho_nao_deve_logar_dados_pessoais()
    {
        var log = new LogDeTeste<FcmNotificador>();
        var notificador = new FcmNotificador(null!, new DispositivosFalso(), log);

        await notificador.EnviarAsync(Criar(Guid.NewGuid()));

        Sentinelas.NaoContem(log.Entradas);
    }

    [Fact]
    public async Task Fcm_com_sucesso_nao_deve_logar_dados_pessoais()
    {
        var log = new LogDeTeste<FcmNotificador>();

        await Enviar(Guid.NewGuid(), log, HttpStatusCode.OK, "{\"name\":\"projects/p/messages/1\"}");

        Sentinelas.NaoContem(log.Entradas);
        Assert.Contains(log.Entradas, e => e.Texto.Contains("1 de 1"));
    }

    [Fact]
    public async Task Fcm_com_token_invalido_nao_deve_logar_dados_pessoais_nem_o_token()
    {
        var log = new LogDeTeste<FcmNotificador>();
        var dispositivos = new DispositivosFalso();

        await Enviar(
            Guid.NewGuid(),
            log,
            HttpStatusCode.NotFound,
            "{\"error\":{\"code\":404,\"message\":\"" + Sentinelas.Token + " " + Sentinelas.Nome + "\",\"status\":\"NOT_FOUND\",\"details\":[{\"@type\":\"type.googleapis.com/google.firebase.fcm.v1.FcmError\",\"errorCode\":\"UNREGISTERED\"}]}}",
            dispositivos);

        Sentinelas.NaoContem(log.Entradas);
        Assert.Single(dispositivos.Removidos);
        Assert.Contains(log.Entradas, e => e.Texto.Contains("removido"));
    }

    [Fact]
    public async Task Fcm_com_falha_nao_deve_logar_a_mensagem_da_excecao_mas_deve_ter_o_tipo()
    {
        var log = new LogDeTeste<FcmNotificador>();

        await Enviar(
            Guid.NewGuid(),
            log,
            HttpStatusCode.InternalServerError,
            "{\"error\":{\"code\":500,\"message\":\"" + Sentinelas.Token + " " + Sentinelas.Telefone + "\",\"status\":\"INTERNAL\"}}");

        Sentinelas.NaoContem(log.Entradas);
        var aviso = Assert.Single(log.Entradas, e => e.Nivel == LogLevel.Warning);
        Assert.Contains("MessagingErrorCode=", aviso.Texto);
        Assert.Contains("FirebaseMessagingException", aviso.Texto);
    }

    private static async Task Enviar(Guid usuarioId, LogDeTeste<FcmNotificador> log, HttpStatusCode status, string corpo, DispositivosFalso? dispositivos = null)
    {
        dispositivos ??= new DispositivosFalso();
        dispositivos.Aparelhos.Add(new DispositivoPush(usuarioId, Sentinelas.Token, "android"));

        var app = FirebaseApp.Create(
            new AppOptions
            {
                Credential = GoogleCredential.FromAccessToken("token-de-teste"),
                ProjectId = "projeto-de-teste",
                HttpClientFactory = new FabricaFalsa(status, corpo)
            },
            Guid.NewGuid().ToString());

        try
        {
            var notificador = new FcmNotificador(FirebaseMessaging.GetMessaging(app), dispositivos, log);
            await notificador.EnviarAsync(Criar(usuarioId));
        }
        finally
        {
            app.Delete();
        }
    }

    private sealed class FabricaFalsa(HttpStatusCode status, string corpo) : HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => new ManipuladorFalso(status, corpo);
    }

    private sealed class ManipuladorFalso(HttpStatusCode status, string corpo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") });
    }

    private sealed class DispositivosFalso : IDispositivoPushRepository
    {
        public List<DispositivoPush> Aparelhos { get; } = [];
        public List<DispositivoPush> Removidos { get; } = [];

        public Task<DispositivoPush?> ObterPorTokenAsync(string token, CancellationToken cancellationToken = default) =>
            Task.FromResult(Aparelhos.FirstOrDefault(a => a.Token == token));

        public Task<List<DispositivoPush>> ListarPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Aparelhos.Where(a => a.UsuarioId == usuarioId).ToList());

        public Task AdicionarAsync(DispositivoPush dispositivo, CancellationToken cancellationToken = default)
        {
            Aparelhos.Add(dispositivo);
            return Task.CompletedTask;
        }

        public void Remover(DispositivoPush dispositivo) => Removidos.Add(dispositivo);
    }
}
