using Microsoft.Extensions.Logging;
using SchoolTransport.Application.Auth;
using SchoolTransport.Application.Common;
using SchoolTransport.Contracts.Auth;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests.Application;

public class AuthServiceLoginTests
{
    private const string Email = "ana@teste.com";
    private const string SenhaCorreta = "senha-certa";

    private readonly RelogioFalso relogio = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly SenhaHasherFalso hasher = new();
    private readonly UsuariosFalso usuarios = new();
    private readonly LoggerCapturador logger = new();
    private readonly PoliticaBloqueioLogin politica = PoliticaBloqueioLogin.Padrao;

    private Usuario CriarUsuarioCadastrado()
    {
        var usuario = new Usuario("Ana", Email, hasher.Gerar(SenhaCorreta), PerfilUsuario.Motorista);
        usuarios.Adicionar(usuario);
        return usuario;
    }

    private AuthService CriarServico()
    {
        var motoristas = new MotoristasFalso();
        usuarios.Todos.ForEach(u => motoristas.Adicionar(new Motorista(u.Id, "Ana", "12345678900", "11999999999")));

        return new AuthService(usuarios, motoristas, new ResponsaveisFalso(), hasher, new TokenFalso(), new UnidadeFalsa(), politica, relogio, logger);
    }

    private static LoginRequest Pedido(string email, string senha) => new() { Email = email, Senha = senha };

    private async Task<string> MensagemDaFalhaAsync(AuthService servico, string email, string senha)
    {
        var excecao = await Assert.ThrowsAsync<CredenciaisInvalidasException>(() => servico.LoginAsync(Pedido(email, senha)));
        return excecao.Message;
    }

    [Fact]
    public async Task Login_com_senha_antiga_de_seis_caracteres_deve_continuar_funcionando()
    {
        var usuario = new Usuario("Ana", Email, hasher.Gerar("abc123"), PerfilUsuario.Motorista);
        usuarios.Adicionar(usuario);
        var servico = CriarServico();

        var resposta = await servico.LoginAsync(Pedido(Email, "abc123"));

        Assert.Equal("token", resposta.Token);
        Assert.Equal(0, usuario.FalhasLogin);
    }

    [Fact]
    public async Task Senha_errada_deve_registrar_falha_e_responder_credenciais_invalidas()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        await MensagemDaFalhaAsync(servico, Email, "errada");

        Assert.Equal(1, usuario.FalhasLogin);
        Assert.Equal(1, hasher.Verificacoes);
    }

    [Fact]
    public async Task Falhas_de_origens_diferentes_devem_bloquear_a_conta()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        for (var i = 0; i < politica.MaximoFalhas; i++)
            await MensagemDaFalhaAsync(servico, Email, $"errada-{i}");

        Assert.True(usuario.EstaBloqueado(relogio.GetUtcNow().UtcDateTime));
    }

    [Fact]
    public async Task Conta_bloqueada_com_senha_correta_deve_falhar_sem_zerar_o_contador_e_verificando_a_senha()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        for (var i = 0; i < politica.MaximoFalhas; i++)
            await MensagemDaFalhaAsync(servico, Email, "errada");

        var verificacoesAntes = hasher.Verificacoes;
        var mensagem = await MensagemDaFalhaAsync(servico, Email, SenhaCorreta);

        Assert.Equal("E-mail ou senha inválidos.", mensagem);
        Assert.Equal(politica.MaximoFalhas, usuario.FalhasLogin);
        Assert.Equal(verificacoesAntes + 1, hasher.Verificacoes);
    }

    [Fact]
    public async Task Tentativa_em_conta_bloqueada_nao_deve_estender_o_bloqueio()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        for (var i = 0; i < politica.MaximoFalhas; i++)
            await MensagemDaFalhaAsync(servico, Email, "errada");

        var bloqueadoAte = usuario.BloqueadoAte;
        await MensagemDaFalhaAsync(servico, Email, "errada");

        Assert.Equal(bloqueadoAte, usuario.BloqueadoAte);
    }

    [Fact]
    public async Task Email_inexistente_deve_verificar_a_senha_uma_vez_e_responder_igual()
    {
        CriarUsuarioCadastrado();
        var servico = CriarServico();

        var mensagemInexistente = await MensagemDaFalhaAsync(servico, "ninguem@teste.com", SenhaCorreta);
        var mensagemSenhaErrada = await MensagemDaFalhaAsync(servico, Email, "errada");

        Assert.Equal(mensagemSenhaErrada, mensagemInexistente);
        Assert.Equal(2, hasher.Verificacoes);
        Assert.Equal(1, hasher.VerificacoesContraHashInexistente);
    }

    [Fact]
    public async Task Usuario_inativo_deve_verificar_a_senha_uma_vez_responder_igual_e_nao_contar_falha()
    {
        var usuario = CriarUsuarioCadastrado();
        usuario.Desativar();
        var servico = CriarServico();

        var mensagem = await MensagemDaFalhaAsync(servico, Email, SenhaCorreta);

        Assert.Equal("E-mail ou senha inválidos.", mensagem);
        Assert.Equal(1, hasher.Verificacoes);
        Assert.Equal(0, usuario.FalhasLogin);
    }

    [Fact]
    public async Task Login_correto_fora_do_bloqueio_deve_zerar_o_contador()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        await MensagemDaFalhaAsync(servico, Email, "errada");
        await MensagemDaFalhaAsync(servico, Email, "errada");

        var resposta = await servico.LoginAsync(Pedido(Email, SenhaCorreta));

        Assert.NotNull(resposta);
        Assert.Equal(0, usuario.FalhasLogin);
        Assert.Null(usuario.BloqueadoAte);
    }

    [Fact]
    public async Task Login_correto_deve_funcionar_depois_que_o_bloqueio_expira()
    {
        CriarUsuarioCadastrado();
        var servico = CriarServico();

        for (var i = 0; i < politica.MaximoFalhas; i++)
            await MensagemDaFalhaAsync(servico, Email, "errada");

        relogio.Avancar(politica.JanelaInicial + TimeSpan.FromSeconds(1));

        var resposta = await servico.LoginAsync(Pedido(Email, SenhaCorreta));

        Assert.NotNull(resposta);
    }

    [Fact]
    public async Task Bloqueio_deve_registrar_aviso_somente_com_o_id_do_usuario()
    {
        var usuario = CriarUsuarioCadastrado();
        var servico = CriarServico();

        for (var i = 0; i < politica.MaximoFalhas; i++)
            await MensagemDaFalhaAsync(servico, Email, "senha-vazada-123");

        var aviso = Assert.Single(logger.Registros, x => x.Nivel == LogLevel.Warning);
        Assert.Contains(usuario.Id.ToString(), aviso.Texto);
        Assert.DoesNotContain(Email, aviso.Texto);
        Assert.DoesNotContain("senha-vazada-123", aviso.Texto);
    }

    private sealed class RelogioFalso(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset agora = inicio;

        public override DateTimeOffset GetUtcNow() => agora;

        public void Avancar(TimeSpan intervalo) => agora += intervalo;
    }

    private sealed class SenhaHasherFalso : ISenhaHasher
    {
        public int Verificacoes { get; private set; }
        public int VerificacoesContraHashInexistente { get; private set; }
        public string HashInexistente => "hash:__inexistente__";

        public string Gerar(string senha) => "hash:" + senha;

        public bool Verificar(string senha, string hash)
        {
            Verificacoes++;

            if (hash == HashInexistente)
                VerificacoesContraHashInexistente++;

            return hash == "hash:" + senha;
        }
    }

    private sealed class UsuariosFalso : IUsuarioRepository
    {
        public List<Usuario> Todos { get; } = [];

        public void Adicionar(Usuario usuario) => Todos.Add(usuario);

        public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Todos.FirstOrDefault(x => x.Email == email));

        public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Todos.FirstOrDefault(x => x.Id == id));

        public Task<bool> EmailEmUsoAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Todos.Any(x => x.Email == email));

        public Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default)
        {
            Todos.Add(usuario);
            return Task.CompletedTask;
        }

        public void Remover(Usuario usuario) => Todos.Remove(usuario);

        public Task<bool> RegistrarFalhaLoginAsync(Usuario usuario, DateTime agoraUtc, PoliticaBloqueioLogin politica, CancellationToken cancellationToken = default) =>
            Task.FromResult(usuario.RegistrarFalhaLogin(agoraUtc, politica));

        public Task ZerarFalhasLoginAsync(Usuario usuario, CancellationToken cancellationToken = default)
        {
            usuario.ZerarFalhasLogin();
            return Task.CompletedTask;
        }
    }

    private sealed class MotoristasFalso : IMotoristaRepository
    {
        private readonly List<Motorista> motoristas = [];

        public void Adicionar(Motorista motorista) => motoristas.Add(motorista);

        public Task<Motorista?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(motoristas.FirstOrDefault(x => x.Id == id));

        public Task<Motorista?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(motoristas.FirstOrDefault(x => x.UsuarioId == usuarioId));

        public Task<Motorista?> ObterPorUsuarioDoAjudanteAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Motorista?>(null);

        public Task AdicionarAsync(Motorista motorista, CancellationToken cancellationToken = default)
        {
            motoristas.Add(motorista);
            return Task.CompletedTask;
        }
    }

    private sealed class ResponsaveisFalso : IResponsavelRepository
    {
        public Task<List<Responsavel>> ListarAsync(Guid motoristaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Responsavel>());

        public Task<Responsavel?> ObterAsync(Guid motoristaId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Responsavel?>(null);

        public Task<Responsavel?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Responsavel?>(null);

        public Task AdicionarAsync(Responsavel responsavel, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class TokenFalso : ITokenService
    {
        public TokenGerado Gerar(Usuario usuario, Guid? motoristaId, Guid? responsavelId) =>
            new("token", DateTime.UtcNow.AddHours(1));
    }

    private sealed class UnidadeFalsa : IUnitOfWork
    {
        public Task SalvarAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class LoggerCapturador : ILogger<AuthService>
    {
        public List<(LogLevel Nivel, string Texto)> Registros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Registros.Add((logLevel, formatter(state, exception)));
    }
}
