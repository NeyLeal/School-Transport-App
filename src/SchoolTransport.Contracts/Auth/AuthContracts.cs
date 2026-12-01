using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Comum;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Auth;

public class RegistrarMotoristaRequest
{
    [TextoObrigatorio(LimitesContrato.Nome, "o nome")]
    public string Nome { get; set; } = string.Empty;

    [EmailObrigatorio]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe a senha.")]
    public string Senha { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Cnh, "a CNH")]
    public string Cnh { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Telefone, "o telefone")]
    public string Telefone { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe o e-mail.")]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe a senha.")]
    public string Senha { get; set; } = string.Empty;
}

public record UsuarioResponse(Guid Id, string Nome, string Email, Perfil Perfil);

public record LoginResponse(string Token, DateTime ExpiraEm, UsuarioResponse Usuario);
