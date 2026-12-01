using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Ajudantes;
using SchoolTransport.Contracts.Alunos;
using SchoolTransport.Contracts.Auth;
using SchoolTransport.Contracts.Comum;
using SchoolTransport.Contracts.Dispositivos;
using SchoolTransport.Contracts.Escolas;
using SchoolTransport.Contracts.Responsaveis;
using SchoolTransport.Contracts.Viagens;

namespace SchoolTransport.UnitTests.Api;

public class ValidacaoDeRequestsTests
{
    private static string Texto(int tamanho) => new('a', tamanho);

    private static List<ValidationResult> Validar(object requisicao)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(requisicao, new ValidationContext(requisicao), resultados, validateAllProperties: true);
        return resultados;
    }

    private static string[] CamposComErro(object requisicao) =>
        Validar(requisicao).SelectMany(r => r.MemberNames).Distinct().ToArray();

    private static RegistrarMotoristaRequest MotoristaValido() =>
        new() { Nome = "Ana", Email = "ana@teste.com", Senha = "Rz7#kP2q", Cnh = "12345", Telefone = "11999999999" };

    private static AlunoRequest AlunoValido() =>
        new()
        {
            EscolaId = Guid.NewGuid(),
            Nome = "Leo",
            ValorMensalidade = 350m,
            EnderecoPadraoIda = "Rua A, 1",
            EnderecoPadraoVolta = "Rua B, 2"
        };

    [Fact]
    public void Requests_validos_devem_passar()
    {
        Assert.Empty(Validar(MotoristaValido()));
        Assert.Empty(Validar(AlunoValido()));
        Assert.Empty(Validar(new EscolaRequest { Nome = "Escola", Endereco = "Rua" }));
        Assert.Empty(Validar(new AjudanteRequest { Nome = "Caio", Telefone = "11988887777" }));
        Assert.Empty(Validar(new ResponsavelRequest { Nome = "Dora", Telefone = "119", Email = "dora@teste.com" }));
        Assert.Empty(Validar(new RegistrarDispositivoRequest { Token = "token", Plataforma = "android" }));
        Assert.Empty(Validar(new AlterarEnderecoRequest { AlunoId = Guid.NewGuid(), Data = new DateOnly(2026, 12, 2), Trajeto = Trajeto.Volta, Endereco = "Rua" }));
    }

    [Fact]
    public void Registro_de_motorista_deve_recusar_cada_campo_acima_do_limite()
    {
        Assert.Empty(Validar(new RegistrarMotoristaRequest { Nome = Texto(150), Email = Texto(190) + "@teste.com", Senha = "Rz7#kP2q", Cnh = Texto(20), Telefone = Texto(30) }));

        Assert.Equal(["Nome"], CamposComErro(new RegistrarMotoristaRequest { Nome = Texto(151), Email = "a@teste.com", Senha = "Rz7#kP2q", Cnh = "1", Telefone = "1" }));
        Assert.Equal(["Cnh"], CamposComErro(new RegistrarMotoristaRequest { Nome = "A", Email = "a@teste.com", Senha = "Rz7#kP2q", Cnh = Texto(21), Telefone = "1" }));
        Assert.Equal(["Telefone"], CamposComErro(new RegistrarMotoristaRequest { Nome = "A", Email = "a@teste.com", Senha = "Rz7#kP2q", Cnh = "1", Telefone = Texto(31) }));
        Assert.Equal(["Email"], CamposComErro(new RegistrarMotoristaRequest { Nome = "A", Email = Texto(191) + "@teste.com", Senha = "Rz7#kP2q", Cnh = "1", Telefone = "1" }));
    }

    [Fact]
    public void Aluno_deve_recusar_endereco_e_nome_acima_do_limite()
    {
        var aluno = AlunoValido();
        aluno.EnderecoPadraoIda = Texto(500);
        aluno.EnderecoPadraoVolta = Texto(500);
        Assert.Empty(Validar(aluno));

        aluno.EnderecoPadraoIda = Texto(501);
        Assert.Equal(["EnderecoPadraoIda"], CamposComErro(aluno));

        aluno.EnderecoPadraoIda = "Rua";
        aluno.EnderecoPadraoVolta = Texto(501);
        Assert.Equal(["EnderecoPadraoVolta"], CamposComErro(aluno));

        aluno.EnderecoPadraoVolta = "Rua";
        aluno.Nome = Texto(151);
        Assert.Equal(["Nome"], CamposComErro(aluno));
    }

    [Fact]
    public void Escola_deve_aceitar_nome_de_200_e_recusar_201()
    {
        Assert.Empty(Validar(new EscolaRequest { Nome = Texto(200), Endereco = Texto(500) }));
        Assert.Equal(["Nome"], CamposComErro(new EscolaRequest { Nome = Texto(201), Endereco = "Rua" }));
        Assert.Equal(["Endereco"], CamposComErro(new EscolaRequest { Nome = "Escola", Endereco = Texto(501) }));
    }

    [Fact]
    public void Dispositivo_deve_recusar_token_e_plataforma_acima_do_limite()
    {
        Assert.Empty(Validar(new RegistrarDispositivoRequest { Token = Texto(512), Plataforma = Texto(20) }));
        Assert.Equal(["Token"], CamposComErro(new RegistrarDispositivoRequest { Token = Texto(513), Plataforma = "ios" }));
        Assert.Equal(["Plataforma"], CamposComErro(new RegistrarDispositivoRequest { Token = "t", Plataforma = Texto(21) }));
        Assert.Equal(["Token"], CamposComErro(new RemoverDispositivoRequest { Token = Texto(513) }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Texto_vazio_ou_em_branco_deve_ter_mensagem_em_portugues(string valor)
    {
        var resultados = Validar(new AjudanteRequest { Nome = valor, Telefone = valor });

        Assert.Equal(["Informe o nome.", "Informe o telefone."], resultados.Select(r => r.ErrorMessage!).Order().ToArray());
    }

    [Fact]
    public void Texto_com_valor_nulo_deve_ter_mensagem_em_portugues()
    {
        var resultados = Validar(new AjudanteRequest { Nome = null!, Telefone = "1" });

        Assert.Equal("Informe o nome.", Assert.Single(resultados).ErrorMessage);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("100000000")]
    [InlineData("99999999.995")]
    public void Mensalidade_fora_da_faixa_deve_ser_recusada(string valor)
    {
        var aluno = AlunoValido();
        aluno.ValorMensalidade = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(["ValorMensalidade"], CamposComErro(aluno));
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("99999999.99")]
    public void Mensalidade_nos_extremos_deve_ser_aceita(string valor)
    {
        var aluno = AlunoValido();
        aluno.ValorMensalidade = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Empty(Validar(aluno));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(99)]
    [InlineData(int.MaxValue)]
    public void Enum_inexistente_deve_ser_recusado_na_borda(int valor)
    {
        Assert.Equal(["Parentesco"], CamposComErro(new VinculoResponsavelRequest { ResponsavelId = Guid.NewGuid(), Parentesco = (Parentesco)valor }));
        Assert.Equal(["Trajeto"], CamposComErro(new AlterarEnderecoRequest { Trajeto = (Trajeto)valor, Endereco = "Rua" }));
    }

    [Theory]
    [InlineData(Parentesco.Pai)]
    [InlineData(Parentesco.Mae)]
    [InlineData(Parentesco.Avo)]
    [InlineData(Parentesco.Outro)]
    public void Parentesco_existente_deve_ser_aceito(Parentesco parentesco)
    {
        Assert.Empty(Validar(new VinculoResponsavelRequest { ResponsavelId = Guid.NewGuid(), Parentesco = parentesco }));
    }

    [Theory]
    [InlineData("ana@teste")]
    [InlineData("ana teste@teste.com")]
    [InlineData("a@b.com'; DROP TABLE Usuarios;--")]
    [InlineData("ana@teste.com\r\nBcc: x@y.com")]
    public void Email_invalido_deve_ter_a_mensagem_padrao(string email)
    {
        var resultado = Assert.Single(Validar(new ResponsavelRequest { Nome = "Dora", Telefone = "1", Email = email }));

        Assert.Equal("E-mail inválido.", resultado.ErrorMessage);
        Assert.Equal(["Email"], resultado.MemberNames);
    }

    [Theory]
    [InlineData("Ana\u0000")]
    [InlineData("Ana\r\nINFO falso")]
    [InlineData("Ana‮odnum")]
    [InlineData("Ana⁧x")]
    public void Nome_com_caractere_de_controle_ou_bidi_deve_ser_recusado(string nome)
    {
        Assert.Equal(["Nome"], CamposComErro(new AjudanteRequest { Nome = nome, Telefone = "1" }));
        Assert.Equal(["Endereco"], CamposComErro(new EscolaRequest { Nome = "Escola", Endereco = nome }));
        Assert.Equal(["Telefone"], CamposComErro(new AjudanteRequest { Nome = "Ana", Telefone = nome }));
    }

    [Fact]
    public void Mensagens_nunca_devem_conter_o_valor_enviado()
    {
        const string sentinela = "SENTINELA-DE-VALOR";
        var resultados = Validar(new AjudanteRequest { Nome = Texto(151) + sentinela, Telefone = sentinela + "\u0000" });

        Assert.All(resultados, r => Assert.DoesNotContain(sentinela, r.ErrorMessage));
    }

    [Fact]
    public void Senha_nula_deve_ter_mensagem_em_portugues_e_vazia_deve_chegar_ao_servico()
    {
        Assert.Equal("Informe a senha.", Assert.Single(Validar(new CriarAcessoRequest { Senha = null! })).ErrorMessage);
        Assert.Empty(Validar(new CriarAcessoRequest { Senha = string.Empty }));
    }
}
