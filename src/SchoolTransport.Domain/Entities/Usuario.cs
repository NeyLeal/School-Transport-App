using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.Domain.Entities;

public class Usuario : AggregateRoot
{
    public string Nome { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string SenhaHash { get; private set; } = string.Empty;
    public PerfilUsuario Perfil { get; private set; }
    public bool Ativo { get; private set; }
    public int FalhasLogin { get; private set; }
    public DateTime? UltimaFalhaLoginEm { get; private set; }
    public DateTime? BloqueadoAte { get; private set; }

    private Usuario() { }

    public Usuario(string nome, string email, string senhaHash, PerfilUsuario perfil)
    {
        Nome = Guard.Obrigatorio(nome, "O nome do usuário é obrigatório.", LimitesDeCampo.Nome);
        Email = Guard.Email(email, "E-mail do usuário inválido.");
        SenhaHash = Guard.Obrigatorio(senhaHash, "A senha do usuário é obrigatória.");
        Perfil = perfil;
        Ativo = true;
    }

    public void AlterarSenha(string novaSenhaHash)
    {
        SenhaHash = Guard.Obrigatorio(novaSenhaHash, "A senha do usuário é obrigatória.");
        MarcarComoAtualizado();
    }

    public bool EstaBloqueado(DateTime agoraUtc) =>
        BloqueadoAte.HasValue && BloqueadoAte.Value > agoraUtc;

    public bool RegistrarFalhaLogin(DateTime agoraUtc, PoliticaBloqueioLogin politica)
    {
        if (UltimaFalhaLoginEm.HasValue && agoraUtc - UltimaFalhaLoginEm.Value >= politica.ReiniciarApos)
        {
            FalhasLogin = 0;
            BloqueadoAte = null;
        }

        FalhasLogin++;
        UltimaFalhaLoginEm = agoraUtc;

        if (FalhasLogin < politica.MaximoFalhas)
            return false;

        BloqueadoAte = agoraUtc + politica.CalcularJanela(FalhasLogin);
        return true;
    }

    public void ZerarFalhasLogin()
    {
        FalhasLogin = 0;
        UltimaFalhaLoginEm = null;
        BloqueadoAte = null;
    }

    public void Ativar()
    {
        Ativo = true;
        MarcarComoAtualizado();
    }

    public void Desativar()
    {
        Ativo = false;
        MarcarComoAtualizado();
    }
}
