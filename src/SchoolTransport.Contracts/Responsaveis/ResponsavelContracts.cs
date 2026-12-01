using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Responsaveis;

public class ResponsavelRequest
{
    [TextoObrigatorio(LimitesContrato.Nome, "o nome")]
    public string Nome { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Telefone, "o telefone")]
    public string Telefone { get; set; } = string.Empty;

    [EmailObrigatorio]
    public string Email { get; set; } = string.Empty;
}

public class CriarAcessoRequest
{
    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe a senha.")]
    public string Senha { get; set; } = string.Empty;
}

public record ResponsavelResponse(Guid Id, string Nome, string Telefone, string Email, bool PossuiAcesso);
