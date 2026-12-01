using SchoolTransport.Application.Common;

namespace SchoolTransport.Infrastructure.Security;

public class BCryptSenhaHasher : ISenhaHasher
{
    private readonly Lazy<string> hashInexistente = new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")));

    public string HashInexistente => hashInexistente.Value;

    public string Gerar(string senha) => BCrypt.Net.BCrypt.HashPassword(senha);

    public bool Verificar(string senha, string hash) => BCrypt.Net.BCrypt.Verify(senha, hash);
}
