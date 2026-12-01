using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Escolas;

public class EscolaRequest
{
    [TextoObrigatorio(LimitesContrato.NomeEscola, "o nome da escola")]
    public string Nome { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Endereco, "o endereço")]
    public string Endereco { get; set; } = string.Empty;
}

public record EscolaResponse(Guid Id, string Nome, string Endereco);
