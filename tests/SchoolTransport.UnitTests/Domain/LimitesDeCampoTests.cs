using System.Diagnostics;
using SchoolTransport.Contracts.Validacao;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.UnitTests.Domain;

public class LimitesDeCampoTests
{
    private static string Texto(int tamanho) => new('a', tamanho);

    [Fact]
    public void Limites_do_contrato_devem_ser_iguais_aos_do_dominio()
    {
        Assert.Equal(LimitesDeCampo.Nome, LimitesContrato.Nome);
        Assert.Equal(LimitesDeCampo.NomeEscola, LimitesContrato.NomeEscola);
        Assert.Equal(LimitesDeCampo.Endereco, LimitesContrato.Endereco);
        Assert.Equal(LimitesDeCampo.Telefone, LimitesContrato.Telefone);
        Assert.Equal(LimitesDeCampo.Cnh, LimitesContrato.Cnh);
        Assert.Equal(LimitesDeCampo.Email, LimitesContrato.Email);
        Assert.Equal(LimitesDeCampo.TokenDispositivo, LimitesContrato.TokenDispositivo);
        Assert.Equal(LimitesDeCampo.Plataforma, LimitesContrato.Plataforma);
        Assert.Equal(LimitesDeCampo.MensalidadeMaxima, decimal.Parse(LimitesContrato.MensalidadeMaxima, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Nome_no_limite_deve_ser_aceito_e_acima_do_limite_recusado()
    {
        _ = new Motorista(Guid.NewGuid(), Texto(LimitesDeCampo.Nome), "123", "11999999999");

        Assert.Throws<DomainException>(() => new Motorista(Guid.NewGuid(), Texto(LimitesDeCampo.Nome + 1), "123", "11999999999"));
    }

    [Fact]
    public void Escola_deve_aceitar_nome_de_200_e_endereco_de_500()
    {
        _ = new Escola(Guid.NewGuid(), Texto(200), Texto(500));

        Assert.Throws<DomainException>(() => new Escola(Guid.NewGuid(), Texto(201), "Rua A"));
        Assert.Throws<DomainException>(() => new Escola(Guid.NewGuid(), "Escola", Texto(501)));
    }

    [Fact]
    public void Aluno_nao_deve_aceitar_endereco_acima_do_limite_nem_mensalidade_fora_da_faixa()
    {
        var motoristaId = Guid.NewGuid();
        var escolaId = Guid.NewGuid();

        _ = new Aluno(motoristaId, escolaId, "Ana", null, LimitesDeCampo.MensalidadeMaxima, Texto(500), Texto(500));

        Assert.Throws<DomainException>(() => new Aluno(motoristaId, escolaId, "Ana", null, 1m, Texto(501), "Rua"));
        Assert.Throws<DomainException>(() => new Aluno(motoristaId, escolaId, "Ana", null, 1m, "Rua", Texto(501)));
        Assert.Throws<DomainException>(() => new Aluno(motoristaId, escolaId, "Ana", null, LimitesDeCampo.MensalidadeMaxima + 0.01m, "Rua", "Rua"));
        Assert.Throws<DomainException>(() => new Aluno(motoristaId, escolaId, "Ana", null, -1m, "Rua", "Rua"));
    }

    [Fact]
    public void Telefone_cnh_e_token_devem_respeitar_os_limites_da_coluna()
    {
        Assert.Throws<DomainException>(() => new Motorista(Guid.NewGuid(), "Ana", Texto(21), "11999999999"));
        Assert.Throws<DomainException>(() => new Motorista(Guid.NewGuid(), "Ana", "123", Texto(31)));
        _ = new DispositivoPush(Guid.NewGuid(), Texto(512), "android");
        Assert.Throws<DomainException>(() => new DispositivoPush(Guid.NewGuid(), Texto(513), "android"));
        Assert.Throws<DomainException>(() => new DispositivoPush(Guid.NewGuid(), "token", Texto(21)));
    }

    [Theory]
    [InlineData("Ana\u0000")]
    [InlineData("Ana\r\nINFO falso")]
    [InlineData("Ana‮odnum")]
    [InlineData("Ana⁦x")]
    [InlineData("Ana‏x")]
    [InlineData("Ana\u007Fx")]
    [InlineData("Ana\u009Fx")]
    public void Nome_com_caractere_de_controle_ou_bidi_deve_ser_recusado(string nome)
    {
        Assert.Throws<DomainException>(() => new Motorista(Guid.NewGuid(), nome, "123", "11999999999"));
        Assert.Throws<DomainException>(() => new Escola(Guid.NewGuid(), "Escola", nome));
    }

    [Fact]
    public void Nome_com_acentos_e_emoji_deve_ser_aceito()
    {
        var motorista = new Motorista(Guid.NewGuid(), "João Conceição 😀", "123", "11999999999");

        Assert.Equal("João Conceição 😀", motorista.Nome);
    }

    [Theory]
    [InlineData("ana@teste.com")]
    [InlineData("Ana.Silva+escola@Sub.Teste.com.br")]
    [InlineData("a_b-c@x.io")]
    public void Email_valido_deve_ser_normalizado_em_minusculas(string email)
    {
        var responsavel = new Responsavel(Guid.NewGuid(), "Ana", "11999999999", email);

        Assert.Equal(email.ToLowerInvariant(), responsavel.Email);
    }

    [Theory]
    [InlineData("ana@teste")]
    [InlineData("ana@@teste.com")]
    [InlineData("ana teste@teste.com")]
    [InlineData("@teste.com")]
    [InlineData("ana@")]
    [InlineData("ana@.com")]
    [InlineData("ana@teste..com")]
    [InlineData("ana@-teste.com")]
    [InlineData("ana@teste.c")]
    [InlineData("a@b.com'; DROP TABLE Usuarios;--")]
    [InlineData("ana@teste.com\r\nBcc: x@y.com")]
    public void Email_invalido_deve_ser_recusado(string email)
    {
        var excecao = Assert.Throws<DomainException>(() => new Responsavel(Guid.NewGuid(), "Ana", "11999999999", email));

        Assert.Equal("E-mail do responsável inválido.", excecao.Message);
    }

    [Fact]
    public void Email_acima_de_200_caracteres_deve_ser_recusado()
    {
        var noLimite = Texto(200 - "@teste.com".Length) + "@teste.com";

        _ = new Responsavel(Guid.NewGuid(), "Ana", "11999999999", noLimite);
        Assert.Throws<DomainException>(() => new Responsavel(Guid.NewGuid(), "Ana", "11999999999", noLimite + "a"));
    }

    [Fact]
    public void Email_gigante_deve_ser_recusado_sem_custo_de_backtracking()
    {
        var entrada = new string('a', 10_000) + "@";
        var relogio = Stopwatch.StartNew();

        Assert.Throws<DomainException>(() => new Responsavel(Guid.NewGuid(), "Ana", "11999999999", entrada));

        Assert.True(relogio.ElapsedMilliseconds < 100);
    }

    [Fact]
    public void Email_com_padrao_patologico_deve_ser_recusado_rapido_no_contrato()
    {
        var entrada = string.Concat(Enumerable.Repeat("a.", 5_000)) + "@" + string.Concat(Enumerable.Repeat("a-", 5_000));
        var relogio = Stopwatch.StartNew();

        Assert.False(TextoSeguro.EmailValido(entrada));

        Assert.True(relogio.ElapsedMilliseconds < 100);
    }

    [Theory]
    [InlineData("ana@teste.com", true)]
    [InlineData("ana@teste", false)]
    [InlineData("ana teste@teste.com", false)]
    public void Contrato_e_dominio_devem_concordar_sobre_o_email(string email, bool valido)
    {
        Assert.Equal(valido, TextoSeguro.EmailValido(email));

        if (valido)
            _ = new Responsavel(Guid.NewGuid(), "Ana", "11999999999", email);
        else
            Assert.Throws<DomainException>(() => new Responsavel(Guid.NewGuid(), "Ana", "11999999999", email));
    }

    [Theory]
    [InlineData("a\u0000b")]
    [InlineData("a\r\nb")]
    [InlineData("a‮b")]
    [InlineData("a⁩b")]
    public void Contrato_e_dominio_devem_concordar_sobre_caracteres_inseguros(string texto)
    {
        Assert.True(TextoSeguro.ContemCaractereInseguro(texto));
        Assert.Throws<DomainException>(() => new Escola(Guid.NewGuid(), texto, "Rua"));
    }
}
