using Microsoft.Extensions.Logging.Abstractions;
using SchoolTransport.Application.Auth;
using SchoolTransport.Application.Common;
using SchoolTransport.Application.Motoristas;
using SchoolTransport.Application.Responsaveis;
using SchoolTransport.Contracts.Ajudantes;
using SchoolTransport.Contracts.Auth;
using SchoolTransport.Contracts.Responsaveis;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;
using SchoolTransport.Domain.Exceptions;

namespace SchoolTransport.UnitTests.Application;

public class SenhaTests
{
    private static string CodigoDe(string? senha) =>
        Assert.Throws<DomainException>(() => Senha.Validar(senha)).Codigo!;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1a2b3c4")]
    [InlineData("       ")]
    public void Senha_com_menos_de_oito_caracteres_deve_ter_codigo_senha_curta(string? senha)
    {
        Assert.Equal("senha_curta", CodigoDe(senha));
    }

    [Fact]
    public void Senha_de_oito_caracteres_fora_da_lista_deve_ser_aceita()
    {
        Senha.Validar("Rz7#kP2q");
    }

    [Fact]
    public void Senha_de_72_bytes_deve_ser_aceita_e_de_73_bytes_recusada()
    {
        Senha.Validar(new string('x', 36) + new string('y', 36));

        Assert.Equal("senha_longa", CodigoDe(new string('x', 36) + new string('y', 37)));
    }

    [Fact]
    public void Tamanho_deve_ser_medido_em_bytes_utf8_e_nao_em_caracteres()
    {
        var comAcento = string.Concat(Enumerable.Repeat("çã", 18));
        var acimaDoLimite = string.Concat(Enumerable.Repeat("çã", 18)) + "ç";

        Senha.Validar(comAcento);
        Assert.Equal("senha_longa", CodigoDe(acimaDoLimite));
    }

    [Fact]
    public void Emoji_deve_contar_quatro_bytes()
    {
        var limite = string.Concat(Enumerable.Repeat("😀", 18));
        var acima = limite + "a";

        Senha.Validar(limite);
        Assert.Equal("senha_longa", CodigoDe(acima));
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("aaaaaaaa")]
    [InlineData("password")]
    [InlineData("senha123")]
    [InlineData("SENHA123")]
    [InlineData("PassWord")]
    [InlineData("abcdefgh")]
    [InlineData("87654321")]
    [InlineData("        ")]
    public void Senha_comum_ou_trivial_deve_ter_codigo_senha_comum(string senha)
    {
        Assert.Equal("senha_comum", CodigoDe(senha));
    }

    [Fact]
    public void Espacos_nas_pontas_devem_contar_no_tamanho_sem_trim()
    {
        Assert.Equal("senha_curta", CodigoDe("  abc12"));
        Senha.Validar("  Rz7kP2  ");
    }

    [Fact]
    public void Mensagem_de_erro_nunca_deve_conter_a_senha()
    {
        const string senha = "SENHA-SECRETA-123-COMUM-TESTE-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        var excecao = Assert.Throws<DomainException>(() => Senha.Validar(senha));

        Assert.DoesNotContain("SECRETA", excecao.Message);
    }

    [Fact]
    public async Task Registro_de_motorista_deve_aplicar_a_regra_nova()
    {
        var usuarios = new UsuariosEmMemoria();
        var unidade = new UnidadeContadora();
        var servico = new AuthService(usuarios, new MotoristasVazio(), new ResponsaveisFalsoSimples(), new HasherDireto(), new TokenSimples(), unidade, PoliticaBloqueioLogin.Padrao, TimeProvider.System, NullLogger<AuthService>.Instance);
        var pedido = new RegistrarMotoristaRequest { Nome = "Ana", Email = "ana@teste.com", Senha = "1234567", Cnh = "123", Telefone = "11999999999" };

        var excecao = await Assert.ThrowsAsync<DomainException>(() => servico.RegistrarMotoristaAsync(pedido));

        Assert.Equal("senha_curta", excecao.Codigo);
        Assert.Empty(usuarios.Todos);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Fact]
    public async Task Acesso_de_ajudante_deve_aplicar_a_regra_nova()
    {
        var motorista = new Motorista(Guid.NewGuid(), "Beto", "123", "11999999999");
        var ajudante = motorista.AdicionarAjudante("Caio", "11988887777");
        var usuarios = new UsuariosEmMemoria();
        var servico = new AjudanteService(new MotoristaRepositorioUnico(motorista), usuarios, new HasherDireto(), new UsuarioAtualFalso(PerfilUsuario.Motorista, motorista.Id), new UnidadeContadora(), new ControleConexoesFalso());

        var excecao = await Assert.ThrowsAsync<DomainException>(() =>
            servico.CriarAcessoAsync(ajudante.Id, new CriarAcessoAjudanteRequest { Email = "caio@teste.com", Senha = "password" }));

        Assert.Equal("senha_comum", excecao.Codigo);
        Assert.Empty(usuarios.Todos);
    }

    [Fact]
    public async Task Acesso_de_responsavel_deve_aplicar_a_regra_nova()
    {
        var motoristaId = Guid.NewGuid();
        var responsavel = new Responsavel(motoristaId, "Dora", "11977776666", "dora@teste.com");
        var usuarios = new UsuariosEmMemoria();
        var servico = new ResponsavelService(new ResponsaveisFalsoSimples(responsavel), usuarios, new HasherDireto(), new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId), new UnidadeContadora());

        var excecao = await Assert.ThrowsAsync<DomainException>(() =>
            servico.CriarAcessoAsync(responsavel.Id, new CriarAcessoRequest { Senha = new string('a', 80) }));

        Assert.Equal("senha_longa", excecao.Codigo);
        Assert.Empty(usuarios.Todos);
    }

    [Fact]
    public async Task Registro_com_senha_valida_deve_gravar_o_usuario()
    {
        var usuarios = new UsuariosEmMemoria();
        var motoristas = new MotoristasVazio();
        var servico = new AuthService(usuarios, motoristas, new ResponsaveisFalsoSimples(), new HasherDireto(), new TokenSimples(), new UnidadeContadora(), PoliticaBloqueioLogin.Padrao, TimeProvider.System, NullLogger<AuthService>.Instance);
        var pedido = new RegistrarMotoristaRequest { Nome = "Ana", Email = "ANA@teste.com", Senha = "Rz7#kP2q", Cnh = "123", Telefone = "11999999999" };

        await servico.RegistrarMotoristaAsync(pedido);

        Assert.Equal("ana@teste.com", Assert.Single(usuarios.Todos).Email);
    }

    private sealed class TokenSimples : ITokenService
    {
        public TokenGerado Gerar(Usuario usuario, Guid? motoristaId, Guid? responsavelId) => new("token", DateTime.UtcNow.AddHours(1));
    }
}
