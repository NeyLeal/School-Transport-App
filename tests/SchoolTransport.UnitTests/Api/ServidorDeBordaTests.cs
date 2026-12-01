using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SchoolTransport.API.Extensions;
using SchoolTransport.API.Services;
using SchoolTransport.Contracts.Alunos;
using SchoolTransport.Contracts.Auth;
using SchoolTransport.Contracts.Viagens;

namespace SchoolTransport.UnitTests.Api;

[ApiController]
[Route("teste")]
public class ControladorDeBordaDeTeste : ControllerBase
{
    [HttpPost("vinculo")]
    public IActionResult Vinculo(VinculoResponsavelRequest request) => Ok(new { request.Parentesco });

    [HttpPost("aluno")]
    public IActionResult Aluno(AlunoRequest request) => Ok();

    [HttpPost("endereco")]
    public IActionResult Endereco(AlterarEnderecoRequest request) => Ok(new { request.Trajeto });

    [HttpPost("login")]
    public IActionResult Login(LoginRequest request) => Ok();

    [HttpPost("corpo")]
    public async Task<IActionResult> Corpo(CancellationToken cancellationToken)
    {
        using var leitor = new StreamReader(Request.Body, Encoding.UTF8);
        var texto = await leitor.ReadToEndAsync(cancellationToken);
        return Ok(texto.Length);
    }
}

public sealed class ServidorDeBordaTests : IAsyncLifetime
{
    private const string Sentinela = "SENTINELA-DO-CLIENTE";

    private readonly List<string> logs = [];
    private WebApplication aplicacao = null!;
    private HttpClient cliente = null!;

    public async Task InitializeAsync()
    {
        var construtor = WebApplication.CreateBuilder();
        construtor.WebHost.UseUrls("http://127.0.0.1:0");
        construtor.WebHost.ConfigureKestrel(kestrel => kestrel.AplicarLimiteDeCorpo());
        construtor.Logging.ClearProviders();
        construtor.Logging.AddProvider(new ProvedorDeLog(logs));
        construtor.Services.AddProblemDetails();
        construtor.Services.AddExceptionHandler<TratadorDeExcecoes>();
        construtor.Services.AddControllers()
            .AddApplicationPart(typeof(ControladorDeBordaDeTeste).Assembly)
            .AddRespostaDeValidacaoSegura();

        aplicacao = construtor.Build();
        aplicacao.UseExceptionHandler();
        aplicacao.MapControllers();
        await aplicacao.StartAsync();

        var endereco = aplicacao.Urls.First();
        cliente = new HttpClient { BaseAddress = new Uri(endereco), Timeout = TimeSpan.FromSeconds(30) };
    }

    public async Task DisposeAsync()
    {
        cliente.Dispose();
        await aplicacao.DisposeAsync();
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> LerAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        return JsonDocument.Parse(texto).RootElement.Clone();
    }

    private static string[] Mensagens(JsonElement corpo, string campo) =>
        corpo.GetProperty("errors").GetProperty(campo).EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task Corpo_acima_de_64_kb_deve_responder_413_sem_500_e_sem_log_de_erro()
    {
        var corpo = new string('a', 70 * 1024);

        var resposta = await cliente.PostAsync("/teste/corpo", Json($"\"{corpo}\""));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resposta.StatusCode);
        Assert.DoesNotContain(logs, l => l.StartsWith("Error") || l.StartsWith("Critical"));
    }

    [Fact]
    public async Task Corpo_de_10_mb_deve_ser_recusado_com_413()
    {
        using var conteudo = new ByteArrayContent(new byte[10 * 1024 * 1024]);
        conteudo.Headers.ContentType = new("application/json");

        var resposta = await cliente.PostAsync("/teste/corpo", conteudo);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resposta.StatusCode);
    }

    [Fact]
    public async Task Corpo_abaixo_do_limite_deve_ser_aceito()
    {
        var resposta = await cliente.PostAsync("/teste/corpo", Json($"\"{new string('a', 60 * 1024)}\""));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Json_malformado_deve_responder_400_com_mensagem_fixa_sem_texto_do_serializador()
    {
        var resposta = await cliente.PostAsync("/teste/vinculo", Json("{ \"parentesco\": " + Sentinela));
        var texto = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.True(texto.Contains("Valor inválido.") || texto.Contains("O corpo da requisição é inválido."), texto);
        Assert.DoesNotContain(Sentinela, texto);
        Assert.DoesNotContain("System.Text.Json", texto);
        Assert.DoesNotContain("LineNumber", texto);
        Assert.DoesNotContain("Path", texto);
        Assert.DoesNotContain("$.", texto);
    }

    [Theory]
    [InlineData("isto nao e json SENTINELA-DO-CLIENTE")]
    [InlineData("[1,2,3]")]
    [InlineData("{")]
    public async Task Corpo_que_nao_e_um_objeto_valido_deve_responder_400_sem_vazar_detalhe(string corpo)
    {
        var resposta = await cliente.PostAsync("/teste/aluno", Json(corpo));
        var texto = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.DoesNotContain(Sentinela, texto);
        Assert.DoesNotContain("System.Text.Json", texto);
        Assert.DoesNotContain("LineNumber", texto);
        Assert.DoesNotContain("BytePositionInLine", texto);
        Assert.DoesNotContain("$", texto);
    }

    [Fact]
    public async Task Enum_com_texto_inexistente_deve_responder_400_sem_valor_enviado_nem_caminho()
    {
        var resposta = await cliente.PostAsync("/teste/vinculo", Json($"{{\"responsavelId\":\"{Guid.NewGuid()}\",\"parentesco\":\"{Sentinela}\"}}"));
        var corpo = await LerAsync(resposta);
        var texto = corpo.ToString();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["Valor inválido."], Mensagens(corpo, "parentesco"));
        Assert.DoesNotContain(Sentinela, texto);
        Assert.DoesNotContain("$.", texto);
        Assert.DoesNotContain("LineNumber", texto);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("99")]
    [InlineData("2147483647")]
    public async Task Enum_numerico_inexistente_deve_responder_400_com_mensagem_em_portugues(string valor)
    {
        var resposta = await cliente.PostAsync("/teste/vinculo", Json($"{{\"responsavelId\":\"{Guid.NewGuid()}\",\"parentesco\":{valor}}}"));
        var corpo = await LerAsync(resposta);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["Parentesco inválido."], Mensagens(corpo, "parentesco"));
    }

    [Fact]
    public async Task Enum_existente_por_nome_deve_ser_aceito()
    {
        var resposta = await cliente.PostAsync("/teste/vinculo", Json($"{{\"responsavelId\":\"{Guid.NewGuid()}\",\"parentesco\":\"Pai\"}}"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Texto_acima_do_limite_deve_responder_400_com_chave_do_contrato_e_sem_o_valor()
    {
        var pedido = new
        {
            escolaId = Guid.NewGuid(),
            nome = new string('a', 151) + Sentinela,
            valorMensalidade = 100,
            enderecoPadraoIda = "Rua A",
            enderecoPadraoVolta = new string('b', 501)
        };

        var resposta = await cliente.PostAsJsonAsync("/teste/aluno", pedido);
        var corpo = await LerAsync(resposta);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["O nome deve ter no máximo 150 caracteres."], Mensagens(corpo, "nome"));
        Assert.Equal(["O endereço de volta deve ter no máximo 500 caracteres."], Mensagens(corpo, "enderecoPadraoVolta"));
        Assert.False(corpo.GetProperty("errors").TryGetProperty("enderecoPadraoIda", out _));
        Assert.DoesNotContain(Sentinela, corpo.ToString());
    }

    [Fact]
    public async Task Corpo_vazio_e_campos_nulos_devem_responder_400_em_portugues()
    {
        var vazio = await cliente.PostAsync("/teste/aluno", Json(string.Empty));
        var nulos = await cliente.PostAsync("/teste/aluno", Json("{\"nome\":null,\"enderecoPadraoIda\":null}"));
        var corpoNulos = await LerAsync(nulos);

        Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nulos.StatusCode);
        Assert.Equal(["Informe o nome."], Mensagens(corpoNulos, "nome"));
        Assert.DoesNotContain("The ", corpoNulos.ToString());
        Assert.DoesNotContain("field is required", corpoNulos.ToString());
    }

    [Fact]
    public async Task Data_invalida_deve_responder_400_sem_o_valor_enviado()
    {
        var resposta = await cliente.PostAsync("/teste/endereco", Json($"{{\"alunoId\":\"{Guid.NewGuid()}\",\"data\":\"{Sentinela}\",\"trajeto\":\"Ida\",\"endereco\":\"Rua\"}}"));
        var corpo = await LerAsync(resposta);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["Valor inválido."], Mensagens(corpo, "data"));
        Assert.DoesNotContain(Sentinela, corpo.ToString());
    }

    [Fact]
    public async Task Login_com_campos_nulos_deve_responder_400_em_portugues()
    {
        var resposta = await cliente.PostAsync("/teste/login", Json("{\"email\":null,\"senha\":null}"));
        var corpo = await LerAsync(resposta);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["Informe o e-mail."], Mensagens(corpo, "email"));
        Assert.Equal(["Informe a senha."], Mensagens(corpo, "senha"));
    }

    [Fact]
    public async Task Login_com_senha_antiga_de_seis_caracteres_deve_passar_pela_borda()
    {
        var resposta = await cliente.PostAsJsonAsync("/teste/login", new { email = "ana@teste.com", senha = "abc123" });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private sealed class ProvedorDeLog(List<string> destino) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Registrador(destino);

        public void Dispose()
        {
        }

        private sealed class Registrador(List<string> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (destino)
                    destino.Add($"{logLevel} {formatter(state, exception)}");
            }
        }
    }
}
