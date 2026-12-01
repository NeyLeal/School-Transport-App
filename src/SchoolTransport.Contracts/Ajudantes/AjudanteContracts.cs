using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Ajudantes;

public class AjudanteRequest
{
    [TextoObrigatorio(LimitesContrato.Nome, "o nome")]
    public string Nome { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Telefone, "o telefone")]
    public string Telefone { get; set; } = string.Empty;
}

public class CriarAcessoAjudanteRequest
{
    [EmailObrigatorio]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe a senha.")]
    public string Senha { get; set; } = string.Empty;
}

public record AjudanteResponse(Guid Id, string Nome, string Telefone, bool PossuiAcesso);
