using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SchoolTransport.API.Services;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.UnitTests.Api;

public class TratadorDeExcecoesTests
{
    private const string Sentinela = "SENTINELA-VALOR-PESSOAL-ana@exemplo.com";

    private readonly CapturaDeLog captura = new();

    private static SqlException CriarSqlException(int numero, string mensagem)
    {
        var erro = (SqlError)RuntimeHelpers.GetUninitializedObject(typeof(SqlError));
        DefinirCampo(erro, nome => nome.Contains("number", StringComparison.OrdinalIgnoreCase), numero);
        DefinirCampo(erro, nome => nome.Contains("message", StringComparison.OrdinalIgnoreCase), mensagem);

        var colecao = (SqlErrorCollection)RuntimeHelpers.GetUninitializedObject(typeof(SqlErrorCollection));
        var lista = typeof(SqlErrorCollection).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .First(c => typeof(System.Collections.IList).IsAssignableFrom(c.FieldType));
        var itens = (System.Collections.IList)Activator.CreateInstance(lista.FieldType)!;
        itens.Add(erro);
        lista.SetValue(colecao, itens);

        var excecao = (SqlException)RuntimeHelpers.GetUninitializedObject(typeof(SqlException));
        typeof(SqlException).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .First(c => c.FieldType == typeof(SqlErrorCollection))
            .SetValue(excecao, colecao);
        typeof(Exception).GetField("_message", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(excecao, mensagem);

        return excecao;
    }

    private static void DefinirCampo(object alvo, Func<string, bool> filtro, object valor)
    {
        var campo = alvo.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .First(c => filtro(c.Name) && c.FieldType == valor.GetType());
        campo.SetValue(alvo, valor);
    }

    private (TratadorDeExcecoes Tratador, DefaultHttpContext Contexto) Criar(CancellationToken requisicaoAbortada = default)
    {
        var provedor = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var contexto = new DefaultHttpContext { RequestServices = provedor, RequestAborted = requisicaoAbortada };
        contexto.Response.Body = new MemoryStream();
        contexto.TraceIdentifier = "trace-1";

        return (new TratadorDeExcecoes(provedor.GetRequiredService<IProblemDetailsService>(), captura), contexto);
    }

    private static string Corpo(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        return new StreamReader(contexto.Response.Body, Encoding.UTF8).ReadToEnd();
    }

    private async Task<(int Status, string Corpo)> TratarAsync(Exception excecao, CancellationToken abortada = default)
    {
        var (tratador, contexto) = Criar(abortada);
        var tratou = await tratador.TryHandleAsync(contexto, excecao, CancellationToken.None);
        Assert.True(tratou);
        return (contexto.Response.StatusCode, Corpo(contexto));
    }

    private static DbUpdateException ErroDeBanco(int numero) =>
        new("Falha ao salvar " + Sentinela, CriarSqlException(numero, $"Cannot insert duplicate key. The duplicate key value is ({Sentinela}). Index IX_Usuarios_Email"));

    [Theory]
    [InlineData(2601)]
    [InlineData(2627)]
    public async Task Violacao_de_indice_unico_deve_responder_409_generico(int numero)
    {
        var (status, corpo) = await TratarAsync(ErroDeBanco(numero));

        Assert.Equal(409, status);
        Assert.Contains("Já existe um registro com estes dados.", corpo);
        Assert.DoesNotContain(Sentinela, corpo);
        Assert.DoesNotContain("IX_Usuarios_Email", corpo);
        Assert.DoesNotContain("duplicate", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Error);
    }

    [Theory]
    [InlineData(2628)]
    [InlineData(547)]
    [InlineData(1205)]
    public async Task Outros_erros_de_banco_devem_responder_500_generico_e_logar_erro(int numero)
    {
        var (status, corpo) = await TratarAsync(ErroDeBanco(numero));

        Assert.Equal(500, status);
        Assert.Contains(TratadorDeExcecoes.MensagemGenerica, corpo);
        Assert.DoesNotContain(Sentinela, corpo);
        var erro = Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error);
        Assert.Contains($"NumeroErroSql={numero}", erro.Texto);
        Assert.Contains("TipoExcecao=DbUpdateException", erro.Texto);
        Assert.Contains("TraceId=trace-1", erro.Texto);
    }

    [Fact]
    public async Task Log_do_erro_de_banco_nunca_deve_conter_a_mensagem_original_nem_a_excecao()
    {
        await TratarAsync(ErroDeBanco(2628));
        await TratarAsync(new InvalidOperationException("falha " + Sentinela, new Exception("interna " + Sentinela)));

        Assert.NotEmpty(captura.Registros);
        Assert.All(captura.Registros, r =>
        {
            Assert.DoesNotContain(Sentinela, r.Texto);
            Assert.DoesNotContain("ana@exemplo.com", r.Texto);
            Assert.Null(r.Excecao);
        });
    }

    [Fact]
    public async Task Erro_de_banco_sem_sql_exception_deve_ser_500_sem_numero()
    {
        var (status, _) = await TratarAsync(new DbUpdateException("falha " + Sentinela, new InvalidOperationException(Sentinela)));

        Assert.Equal(500, status);
        Assert.Contains("NumeroErroSql=(null)", Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error).Texto);
    }

    [Fact]
    public async Task Conflito_de_concorrencia_deve_responder_409_sem_log_de_erro()
    {
        var (status, corpo) = await TratarAsync(new DbUpdateConcurrencyException("falha " + Sentinela));

        Assert.Equal(409, status);
        Assert.Contains("Os dados foram alterados por outra operação.", corpo);
        Assert.DoesNotContain(Sentinela, corpo);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Error);
    }

    [Fact]
    public async Task Corpo_acima_do_limite_deve_responder_413_sem_log_de_erro()
    {
        var excecao = new BadHttpRequestException("Request body too large. " + Sentinela, StatusCodes.Status413PayloadTooLarge);

        var (status, corpo) = await TratarAsync(excecao);

        Assert.Equal(413, status);
        Assert.DoesNotContain(Sentinela, corpo);
        Assert.DoesNotContain("Request body", corpo);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Error);
    }

    [Fact]
    public async Task Requisicao_malformada_deve_manter_o_status_da_excecao_sem_vazar_texto()
    {
        var excecao = new BadHttpRequestException("Malformed " + Sentinela, StatusCodes.Status400BadRequest);

        var (status, corpo) = await TratarAsync(excecao);

        Assert.Equal(400, status);
        Assert.DoesNotContain(Sentinela, corpo);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Error);
    }

    [Fact]
    public async Task Cancelamento_do_cliente_nao_deve_gerar_500_nem_log_de_erro()
    {
        using var origem = new CancellationTokenSource();
        await origem.CancelAsync();
        var (tratador, contexto) = Criar(origem.Token);

        var tratou = await tratador.TryHandleAsync(contexto, new OperationCanceledException(origem.Token), CancellationToken.None);

        Assert.True(tratou);
        Assert.Equal(TratadorDeExcecoes.StatusRequisicaoCancelada, contexto.Response.StatusCode);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Information);
    }

    [Fact]
    public async Task Cancelamento_sem_abortar_a_requisicao_deve_ser_tratado_como_erro_inesperado()
    {
        var (status, _) = await TratarAsync(new OperationCanceledException());

        Assert.Equal(500, status);
        Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error);
    }

    [Fact]
    public async Task Erro_inesperado_deve_logar_so_o_tipo_e_o_trace()
    {
        var (status, corpo) = await TratarAsync(new InvalidOperationException("falha " + Sentinela));

        Assert.Equal(500, status);
        Assert.DoesNotContain(Sentinela, corpo);
        Assert.DoesNotContain("InvalidOperationException", corpo);
        var erro = Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error);
        Assert.Contains("TipoExcecao=InvalidOperationException", erro.Texto);
        Assert.Null(erro.Excecao);
    }

    [Fact]
    public async Task Log_de_erro_inesperado_deve_trazer_a_pilha_externa_e_interna_sem_as_mensagens()
    {
        var interna = LancarEPegar(new InvalidOperationException("interna Fulano Teste 11999990000"));
        var externa = LancarEPegar(new ApplicationException("externa Fulano Teste 11999990000", interna));

        var (status, corpo) = await TratarAsync(externa);

        Assert.Equal(500, status);
        Assert.DoesNotContain("Fulano", corpo);
        var erro = Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error);
        Assert.Contains(nameof(LancarEPegar), erro.Texto);
        Assert.Contains(nameof(ApplicationException), erro.Texto);
        Assert.DoesNotContain("Fulano", erro.Texto);
        Assert.DoesNotContain("11999990000", erro.Texto);
        Assert.Null(erro.Excecao);
    }

    [Fact]
    public async Task Log_de_erro_de_banco_deve_trazer_tipo_numero_trace_e_pilha()
    {
        await TratarAsync(LancarEPegar(ErroDeBanco(2628)));

        var erro = Assert.Single(captura.Registros, r => r.Nivel == LogLevel.Error);
        Assert.Contains("NumeroErroSql=2628", erro.Texto);
        Assert.Contains("TraceId=trace-1", erro.Texto);
        Assert.Contains(nameof(LancarEPegar), erro.Texto);
        Assert.DoesNotContain(Sentinela, erro.Texto);
    }

    private static Exception LancarEPegar(Exception excecao)
    {
        try
        {
            throw excecao;
        }
        catch (Exception capturada)
        {
            return capturada;
        }
    }
    [Fact]
    public async Task Regra_de_negocio_com_codigo_deve_expor_o_campo_codigo()
    {
        var (status, corpo) = await TratarAsync(new DomainException("A senha deve ter pelo menos 8 caracteres.", "senha_curta"));

        Assert.Equal(400, status);
        using var documento = JsonDocument.Parse(corpo);
        Assert.Equal("senha_curta", documento.RootElement.GetProperty("codigo").GetString());
        Assert.Equal("A senha deve ter pelo menos 8 caracteres.", documento.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Regra_de_negocio_sem_codigo_nao_deve_ter_o_campo_codigo()
    {
        var (_, corpo) = await TratarAsync(new DomainException("Mensagem."));

        using var documento = JsonDocument.Parse(corpo);
        Assert.False(documento.RootElement.TryGetProperty("codigo", out _));
    }

    [Theory]
    [MemberData(nameof(ExcecoesDeAplicacao))]
    public async Task Excecoes_de_aplicacao_devem_manter_o_status(Exception excecao, int esperado)
    {
        var (status, _) = await TratarAsync(excecao);

        Assert.Equal(esperado, status);
        Assert.DoesNotContain(captura.Registros, r => r.Nivel >= LogLevel.Error);
    }

    public static IEnumerable<object[]> ExcecoesDeAplicacao() =>
    [
        [new NaoEncontradoException("Aluno não encontrado."), 404],
        [new AcessoNegadoException("Negado."), 403],
        [new ConflitoException("Conflito."), 409],
        [new CredenciaisInvalidasException(), 401],
        [new DomainException("Regra."), 400]
    ];

    [Fact]
    public async Task Resposta_nunca_deve_trazer_pilha_nem_nome_de_tipo()
    {
        var (_, corpo) = await TratarAsync(ErroDeBanco(2628));

        Assert.DoesNotContain("StackTrace", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SqlException", corpo);
        Assert.DoesNotContain("DbUpdateException", corpo);
        Assert.DoesNotContain(" at ", corpo);
    }

    private sealed class CapturaDeLog : ILogger<TratadorDeExcecoes>
    {
        public List<(LogLevel Nivel, string Texto, Exception? Excecao)> Registros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Registros.Add((logLevel, formatter(state, exception) + (exception is null ? string.Empty : exception.ToString()), exception));
    }
}
