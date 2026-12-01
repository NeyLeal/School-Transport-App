using Microsoft.Extensions.Logging;
using SchoolTransport.Application.Notificacoes;

namespace SchoolTransport.Infrastructure.Servicos;

public class LogNotificador(ILogger<LogNotificador> logger) : INotificador
{
    public Task EnviarAsync(Notificacao notificacao, CancellationToken cancellationToken = default)
    {
        if (notificacao.UsuarioId is { } usuarioId)
            logger.LogInformation("Notificação processada para o usuário {UsuarioId}.", usuarioId);
        else
            logger.LogInformation("Notificação processada para destinatário sem usuário.");

        return Task.CompletedTask;
    }
}
