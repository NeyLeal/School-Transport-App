using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Comum;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Alunos;

public class AlunoRequest
{
    public Guid EscolaId { get; set; }

    [TextoObrigatorio(LimitesContrato.Nome, "o nome")]
    public string Nome { get; set; } = string.Empty;

    public DateOnly? DataNascimento { get; set; }

    [Range(typeof(decimal), LimitesContrato.MensalidadeMinima, LimitesContrato.MensalidadeMaxima, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "O valor da mensalidade deve ser maior que zero e de até 99.999.999,99.")]
    public decimal ValorMensalidade { get; set; }

    [TextoObrigatorio(LimitesContrato.Endereco, "o endereço de ida")]
    public string EnderecoPadraoIda { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Endereco, "o endereço de volta")]
    public string EnderecoPadraoVolta { get; set; } = string.Empty;
}

public class VinculoResponsavelRequest
{
    public Guid ResponsavelId { get; set; }

    [EnumDataType(typeof(Parentesco), ErrorMessage = "Parentesco inválido.")]
    public Parentesco Parentesco { get; set; } = Parentesco.Mae;

    public bool PodeAlterarEndereco { get; set; } = true;
    public bool RecebeNotificacoes { get; set; } = true;
}

public record AlunoResponse(
    Guid Id,
    string Nome,
    Guid EscolaId,
    string EscolaNome,
    DateOnly? DataNascimento,
    decimal ValorMensalidade,
    string EnderecoPadraoIda,
    string EnderecoPadraoVolta,
    bool Ativo);

public record VinculoResponsavelResponse(
    Guid ResponsavelId,
    string Nome,
    string Telefone,
    Parentesco Parentesco,
    bool PodeAlterarEndereco,
    bool RecebeNotificacoes);

public record AlunoDetalheResponse(AlunoResponse Aluno, IReadOnlyList<VinculoResponsavelResponse> Responsaveis);
