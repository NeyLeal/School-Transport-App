using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Comum;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Viagens;

public class GerarViagensRequest
{
    public DateOnly Data { get; set; }
}

public class PresencaRequest
{
    public Guid AlunoId { get; set; }
    public DateOnly Data { get; set; }
}

public class AlterarEnderecoRequest
{
    public Guid AlunoId { get; set; }
    public DateOnly Data { get; set; }
    [EnumDataType(typeof(Trajeto), ErrorMessage = "Trajeto inválido.")]
    public Trajeto Trajeto { get; set; } = Trajeto.Ida;

    [TextoObrigatorio(LimitesContrato.Endereco, "o endereço")]
    public string Endereco { get; set; } = string.Empty;
}

public record GerarViagensResponse(int Criadas);

public record ViagemResponse(
    Guid Id,
    Guid AlunoId,
    string AlunoNome,
    string EscolaNome,
    DateOnly Data,
    StatusPresenca Status,
    EtapaViagem Etapa,
    string EnderecoIda,
    string EnderecoVolta,
    DateTime? HorarioEntradaVanIda,
    DateTime? HorarioChegadaEscola,
    DateTime? HorarioEntradaVanVolta,
    DateTime? HorarioChegadaEmCasa);

public record MeuAlunoResponse(
    Guid AlunoId,
    string Nome,
    string EscolaNome,
    bool PodeAlterarEndereco,
    ViagemResponse? ViagemDeHoje);
