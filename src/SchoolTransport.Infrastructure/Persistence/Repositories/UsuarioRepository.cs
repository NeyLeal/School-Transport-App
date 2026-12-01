using Microsoft.EntityFrameworkCore;
using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;

namespace SchoolTransport.Infrastructure.Persistence.Repositories;

public class UsuarioRepository(SchoolTransportDbContext context) : IUsuarioRepository
{
    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken cancellationToken = default) =>
        context.Usuarios.FirstOrDefaultAsync(x => x.Email == email, cancellationToken);

    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Usuarios.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Remover(Usuario usuario) =>
        context.Usuarios.Remove(usuario);

    public Task<bool> EmailEmUsoAsync(string email, CancellationToken cancellationToken = default) =>
        context.Usuarios.AnyAsync(x => x.Email == email, cancellationToken);

    public async Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default) =>
        await context.Usuarios.AddAsync(usuario, cancellationToken);

    public async Task<bool> RegistrarFalhaLoginAsync(Usuario usuario, DateTime agoraUtc, PoliticaBloqueioLogin politica, CancellationToken cancellationToken = default)
    {
        const int tentativasMaximas = 10;

        for (var tentativa = 1; ; tentativa++)
        {
            var bloqueou = usuario.RegistrarFalhaLogin(agoraUtc, politica);

            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return bloqueou;
            }
            catch (DbUpdateConcurrencyException excecao) when (tentativa < tentativasMaximas)
            {
                foreach (var entrada in excecao.Entries)
                    await entrada.ReloadAsync(cancellationToken);
            }
        }
    }

    public async Task ZerarFalhasLoginAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        usuario.ZerarFalhasLogin();

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
        }
    }
}
