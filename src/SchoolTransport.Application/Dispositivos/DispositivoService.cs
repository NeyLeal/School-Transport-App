using SchoolTransport.Application.Common;
using SchoolTransport.Contracts.Dispositivos;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.Application.Dispositivos;

public class DispositivoService(IDispositivoPushRepository dispositivos, IUsuarioAtual usuarioAtual, IUnitOfWork unitOfWork)
{
    private static readonly HashSet<string> PlataformasPermitidas = ["android", "ios", "web", "windows"];

    public async Task RegistrarAsync(RegistrarDispositivoRequest request, CancellationToken cancellationToken = default)
    {
        var token = request.Token?.Trim() ?? string.Empty;
        var plataforma = NormalizarPlataforma(request.Plataforma);
        var dispositivo = await dispositivos.ObterPorTokenAsync(token, cancellationToken);

        // O mesmo aparelho pode trocar de usuário (logout/login); o token passa a ser de quem entrou por último.
        if (dispositivo is null)
            await dispositivos.AdicionarAsync(new DispositivoPush(usuarioAtual.UsuarioId, token, plataforma), cancellationToken);
        else
            dispositivo.VincularA(usuarioAtual.UsuarioId, plataforma);

        await unitOfWork.SalvarAsync(cancellationToken);
    }

    private static string NormalizarPlataforma(string? plataforma)
    {
        var normalizada = (plataforma ?? string.Empty).Trim().ToLowerInvariant();

        return PlataformasPermitidas.Contains(normalizada)
            ? normalizada
            : throw new DomainException("Plataforma inválida. Use android, ios, web ou windows.");
    }

    public async Task RemoverAsync(RemoverDispositivoRequest request, CancellationToken cancellationToken = default)
    {
        var dispositivo = await dispositivos.ObterPorTokenAsync(request.Token?.Trim() ?? string.Empty, cancellationToken);

        if (dispositivo is null || dispositivo.UsuarioId != usuarioAtual.UsuarioId)
            return;

        dispositivos.Remover(dispositivo);
        await unitOfWork.SalvarAsync(cancellationToken);
    }
}
