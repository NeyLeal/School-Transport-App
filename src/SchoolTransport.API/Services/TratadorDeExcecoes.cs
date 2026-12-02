using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.API.Services;

public class TratadorDeExcecoes(IProblemDetailsService problemDetails, ILogger<TratadorDeExcecoes> logger) : IExceptionHandler
{
    public const int StatusRequisicaoCancelada = 499;
    public const string MensagemGenerica = "Não foi possível concluir a operação.";

    private static readonly int[] ViolacoesDeIndiceUnico = [2601, 2627];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Requisição cancelada pelo cliente. TraceId={TraceId}", httpContext.TraceIdentifier);
            httpContext.Response.StatusCode = StatusRequisicaoCancelada;
            return true;
        }

        var (status, titulo, detalhe) = Classificar(exception);

        if (status == StatusCodes.Status500InternalServerError)
            RegistrarFalha(httpContext, exception);

        httpContext.Response.StatusCode = status;

        var problema = new ProblemDetails { Status = status, Title = titulo, Detail = detalhe };

        if (exception is DomainException { Codigo: { } codigo })
            problema.Extensions["codigo"] = codigo;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problema
        });
    }

    public static int? ObterNumeroSql(Exception exception)
    {
        for (var atual = exception; atual is not null; atual = atual.InnerException)
        {
            if (atual is SqlException sql)
                return sql.Number;
        }

        return null;
    }

    private static (int Status, string Titulo, string Detalhe) Classificar(Exception exception) => exception switch
    {
        DomainException => (StatusCodes.Status400BadRequest, "Regra de negócio violada", exception.Message),
        NaoEncontradoException => (StatusCodes.Status404NotFound, "Recurso não encontrado", exception.Message),
        AcessoNegadoException => (StatusCodes.Status403Forbidden, "Acesso negado", exception.Message),
        ConflitoException => (StatusCodes.Status409Conflict, "Conflito", exception.Message),
        CredenciaisInvalidasException => (StatusCodes.Status401Unauthorized, "Não autorizado", exception.Message),
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflito de concorrência", "Os dados foram alterados por outra operação. Atualize e tente novamente."),
        DbUpdateException when ObterNumeroSql(exception) is { } numero && ViolacoesDeIndiceUnico.Contains(numero) =>
            (StatusCodes.Status409Conflict, "Conflito ao salvar os dados", "Já existe um registro com estes dados."),
        BadHttpRequestException requisicao => ClassificarRequisicaoInvalida(requisicao.StatusCode),
        _ => (StatusCodes.Status500InternalServerError, "Erro inesperado", MensagemGenerica)
    };

    private static (int Status, string Titulo, string Detalhe) ClassificarRequisicaoInvalida(int status) =>
        status == StatusCodes.Status413PayloadTooLarge
            ? (status, "Requisição grande demais", "O corpo da requisição excede o tamanho permitido.")
            : (status is >= 400 and < 500 ? status : StatusCodes.Status400BadRequest, "Requisição inválida", "A requisição é inválida.");

    private void RegistrarFalha(HttpContext httpContext, Exception exception)
    {
        if (exception is DbUpdateException)
        {
            logger.LogError(
                "Falha ao salvar no banco de dados. TipoExcecao={TipoExcecao} NumeroErroSql={NumeroErroSql} TraceId={TraceId} Falha={Falha}",
                exception.GetType().Name,
                ObterNumeroSql(exception),
                httpContext.TraceIdentifier,
                DescricaoDeFalha.De(exception));
            return;
        }

        logger.LogError(
            "Erro não tratado. TipoExcecao={TipoExcecao} TraceId={TraceId} Falha={Falha}",
            exception.GetType().Name,
            httpContext.TraceIdentifier,
            DescricaoDeFalha.De(exception));
    }
}
