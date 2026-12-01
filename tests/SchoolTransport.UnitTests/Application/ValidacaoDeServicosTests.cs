using SchoolTransport.Application.Alunos;
using SchoolTransport.Application.Common;
using SchoolTransport.Application.Dispositivos;
using SchoolTransport.Application.Viagens;
using SchoolTransport.Contracts.Alunos;
using SchoolTransport.Contracts.Comum;
using SchoolTransport.Contracts.Dispositivos;
using SchoolTransport.Contracts.Viagens;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;
using SchoolTransport.Domain.Exceptions;
using TrajetoContrato = SchoolTransport.Contracts.Comum.Trajeto;
using ParentescoDominio = SchoolTransport.Domain.Enums.ParentescoResponsavel;

namespace SchoolTransport.UnitTests.Application;

public class ValidacaoDeServicosTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 1);

    private readonly Guid motoristaId = Guid.NewGuid();
    private readonly UnidadeContadora unidade = new();
    private readonly PublicadorFalso publicador = new();
    private readonly ViagensFalso viagens = new();

    private Aluno NovoAluno() => new(motoristaId, Guid.NewGuid(), "Leo", null, 350m, "Rua A", "Rua B");

    private Responsavel NovoResponsavel() => new(motoristaId, "Dora", "11977776666", "dora@teste.com");

    private AlunoService CriarServicoDeAluno(Aluno aluno, Responsavel? responsavel = null, Escola? escola = null) =>
        new(
            new AlunosFalso(aluno),
            new EscolasFalso(escola ?? new Escola(motoristaId, "Escola", "Rua")),
            new ResponsaveisFalsoSimples(responsavel is null ? [] : [responsavel]),
            new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId),
            unidade,
            new ControleConexoesFalso(),
            new RelogioFixo(Hoje));

    private ViagemService CriarServicoDeViagem(IUsuarioAtual usuario, params Aluno[] alunos) =>
        new(viagens, new AlunosFalso(alunos), new MotoristasVazio(), usuario, new RelogioFixo(Hoje), unidade, publicador);

    private UsuarioAtualFalso Motorista() => new(PerfilUsuario.Motorista, motoristaId);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(99)]
    [InlineData(int.MaxValue)]
    public async Task Vincular_responsavel_com_parentesco_inexistente_deve_falhar_sem_gravar(int parentesco)
    {
        var aluno = NovoAluno();
        var responsavel = NovoResponsavel();
        var servico = CriarServicoDeAluno(aluno, responsavel);
        var pedido = new VinculoResponsavelRequest { ResponsavelId = responsavel.Id, Parentesco = (Parentesco)parentesco };

        var excecao = await Assert.ThrowsAsync<DomainException>(() => servico.VincularResponsavelAsync(aluno.Id, pedido));

        Assert.Equal("Parentesco inválido.", excecao.Message);
        Assert.Empty(aluno.Responsaveis);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public async Task Atualizar_vinculo_com_parentesco_inexistente_deve_falhar_sem_gravar(int parentesco)
    {
        var aluno = NovoAluno();
        var responsavel = NovoResponsavel();
        aluno.VincularResponsavel(responsavel.Id, ParentescoDominio.Pai);
        var servico = CriarServicoDeAluno(aluno, responsavel);
        var pedido = new VinculoResponsavelRequest { ResponsavelId = responsavel.Id, Parentesco = (Parentesco)parentesco };

        await Assert.ThrowsAsync<DomainException>(() => servico.AtualizarVinculoAsync(aluno.Id, pedido));

        Assert.Equal(ParentescoDominio.Pai, aluno.Responsaveis.Single().Parentesco);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Fact]
    public async Task Vincular_responsavel_com_parentesco_valido_deve_gravar()
    {
        var aluno = NovoAluno();
        var responsavel = NovoResponsavel();
        var servico = CriarServicoDeAluno(aluno, responsavel);

        await servico.VincularResponsavelAsync(aluno.Id, new VinculoResponsavelRequest { ResponsavelId = responsavel.Id, Parentesco = Parentesco.Avo });

        Assert.Equal(ParentescoDominio.Avo, aluno.Responsaveis.Single().Parentesco);
        Assert.Equal(1, unidade.Gravacoes);
    }

    private static AlunoRequest PedidoDeAluno(DateOnly? nascimento, Guid? escolaId = null) =>
        new()
        {
            EscolaId = escolaId ?? Guid.NewGuid(),
            Nome = "Leo",
            DataNascimento = nascimento,
            ValorMensalidade = 100m,
            EnderecoPadraoIda = "Rua A",
            EnderecoPadraoVolta = "Rua B"
        };

    [Theory]
    [InlineData(1)]
    [InlineData(365)]
    public async Task Data_de_nascimento_futura_deve_ser_recusada(int dias)
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeAluno(aluno);

        var excecao = await Assert.ThrowsAsync<DomainException>(() => servico.AtualizarAsync(aluno.Id, PedidoDeAluno(Hoje.AddDays(dias))));

        Assert.Equal("A data de nascimento não pode ser futura.", excecao.Message);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Fact]
    public async Task Data_de_nascimento_com_mais_de_100_anos_deve_ser_recusada()
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeAluno(aluno);

        await Assert.ThrowsAsync<DomainException>(() => servico.AtualizarAsync(aluno.Id, PedidoDeAluno(Hoje.AddYears(-100).AddDays(-1))));
        await Assert.ThrowsAsync<DomainException>(() => servico.AtualizarAsync(aluno.Id, PedidoDeAluno(new DateOnly(1900, 1, 1))));
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Fact]
    public async Task Data_de_nascimento_de_hoje_e_de_100_anos_atras_deve_ser_aceita()
    {
        var aluno = NovoAluno();
        var escola = new Escola(motoristaId, "Escola", "Rua");
        var servico = new AlunoService(
            new AlunosFalso(aluno),
            new EscolasFalso(escola),
            new ResponsaveisFalsoSimples(),
            new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId),
            unidade,
            new ControleConexoesFalso(),
            new RelogioFixo(Hoje));

        await servico.AtualizarAsync(aluno.Id, PedidoDeAluno(Hoje, escola.Id));
        await servico.AtualizarAsync(aluno.Id, PedidoDeAluno(Hoje.AddYears(-100), escola.Id));
        await servico.AtualizarAsync(aluno.Id, PedidoDeAluno(null, escola.Id));

        Assert.Equal(3, unidade.Gravacoes);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(366, true)]
    [InlineData(367, false)]
    [InlineData(-1, false)]
    [InlineData(3000, false)]
    public async Task Gerar_viagens_deve_aceitar_so_de_hoje_ate_366_dias(int dias, bool aceita)
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeViagem(Motorista(), aluno);
        var pedido = new GerarViagensRequest { Data = Hoje.AddDays(dias) };

        if (aceita)
        {
            var resposta = await servico.GerarAsync(pedido);
            Assert.Equal(1, resposta.Criadas);
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(() => servico.GerarAsync(pedido));
            Assert.Empty(viagens.Adicionadas);
            Assert.Equal(0, unidade.Gravacoes);
        }
    }

    [Fact]
    public async Task Gerar_viagens_com_data_padrao_do_json_deve_ser_recusada()
    {
        var servico = CriarServicoDeViagem(Motorista(), NovoAluno());

        await Assert.ThrowsAsync<DomainException>(() => servico.GerarAsync(new GerarViagensRequest()));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(366, true)]
    [InlineData(367, false)]
    [InlineData(-1, false)]
    public async Task Ausencia_e_presenca_devem_respeitar_a_janela_de_datas(int dias, bool aceita)
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeViagem(Motorista(), aluno);
        var pedido = new PresencaRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(dias) };

        if (aceita)
        {
            await servico.InformarAusenciaAsync(pedido);
            await servico.ConfirmarPresencaAsync(pedido);
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(() => servico.InformarAusenciaAsync(pedido));
            await Assert.ThrowsAsync<DomainException>(() => servico.ConfirmarPresencaAsync(pedido));
            Assert.Equal(0, unidade.Gravacoes);
        }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(366, true)]
    [InlineData(367, false)]
    [InlineData(-1, false)]
    public async Task Alterar_endereco_deve_respeitar_a_janela_de_datas(int dias, bool aceita)
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeViagem(Motorista(), aluno);
        var pedido = new AlterarEnderecoRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(dias), Trajeto = TrajetoContrato.Ida, Endereco = "Rua Nova" };

        if (aceita)
            await servico.AlterarEnderecoAsync(pedido);
        else
            await Assert.ThrowsAsync<DomainException>(() => servico.AlterarEnderecoAsync(pedido));

        Assert.Equal(aceita ? 1 : 0, unidade.Gravacoes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(99)]
    [InlineData(int.MaxValue)]
    public async Task Alterar_endereco_com_trajeto_inexistente_deve_falhar_sem_gravar(int trajeto)
    {
        var aluno = NovoAluno();
        var servico = CriarServicoDeViagem(Motorista(), aluno);
        var pedido = new AlterarEnderecoRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(5), Trajeto = (TrajetoContrato)trajeto, Endereco = "Rua Nova" };

        var excecao = await Assert.ThrowsAsync<DomainException>(() => servico.AlterarEnderecoAsync(pedido));

        Assert.Equal("Trajeto inválido.", excecao.Message);
        Assert.Equal(0, unidade.Gravacoes);
        Assert.Empty(viagens.Adicionadas);
    }

    [Fact]
    public async Task Responsavel_de_aluno_de_outro_motorista_deve_receber_nao_encontrado_igual_ao_inexistente()
    {
        var aluno = NovoAluno();
        var vinculado = NovoResponsavel();
        aluno.VincularResponsavel(vinculado.Id, ParentescoDominio.Mae);
        var intruso = new UsuarioAtualFalso(PerfilUsuario.Responsavel, motoristaId, Guid.NewGuid());
        var servico = CriarServicoDeViagem(intruso, aluno);
        var pedido = new PresencaRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(1) };

        var deOutro = await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.InformarAusenciaAsync(pedido));
        var inexistente = await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.InformarAusenciaAsync(new PresencaRequest { AlunoId = Guid.NewGuid(), Data = Hoje.AddDays(1) }));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.ConfirmarPresencaAsync(pedido));
        await Assert.ThrowsAsync<NaoEncontradoException>(() => servico.AlterarEnderecoAsync(new AlterarEnderecoRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(5), Trajeto = TrajetoContrato.Ida, Endereco = "Rua" }));

        Assert.Equal("Aluno não encontrado.", deOutro.Message);
        Assert.Equal(inexistente.Message, deOutro.Message);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Fact]
    public async Task Responsavel_vinculado_sem_permissao_de_endereco_deve_continuar_com_regra_de_negocio()
    {
        var aluno = NovoAluno();
        var responsavel = NovoResponsavel();
        aluno.VincularResponsavel(responsavel.Id, ParentescoDominio.Mae, podeAlterarEndereco: false);
        var usuario = new UsuarioAtualFalso(PerfilUsuario.Responsavel, motoristaId, responsavel.Id);
        var servico = CriarServicoDeViagem(usuario, aluno);

        await Assert.ThrowsAsync<DomainException>(() =>
            servico.AlterarEnderecoAsync(new AlterarEnderecoRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(5), Trajeto = TrajetoContrato.Ida, Endereco = "Rua" }));
        await servico.InformarAusenciaAsync(new PresencaRequest { AlunoId = aluno.Id, Data = Hoje.AddDays(5) });

        Assert.Equal(1, unidade.Gravacoes);
    }

    [Fact]
    public async Task Registrar_dispositivo_deve_normalizar_a_plataforma_em_minusculas()
    {
        var dispositivos = new DispositivosEmMemoria();
        var servico = new DispositivoService(dispositivos, new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId), unidade);

        await servico.RegistrarAsync(new RegistrarDispositivoRequest { Token = "token-1", Plataforma = "  AnDroid " });

        Assert.Equal("android", Assert.Single(dispositivos.Todos).Plataforma);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("")]
    [InlineData("androidddddddddddddddd")]
    [InlineData("android; drop")]
    public async Task Registrar_dispositivo_com_plataforma_fora_da_lista_deve_falhar(string plataforma)
    {
        var dispositivos = new DispositivosEmMemoria();
        var servico = new DispositivoService(dispositivos, new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId), unidade);

        await Assert.ThrowsAsync<DomainException>(() => servico.RegistrarAsync(new RegistrarDispositivoRequest { Token = "token-1", Plataforma = plataforma }));

        Assert.Empty(dispositivos.Todos);
        Assert.Equal(0, unidade.Gravacoes);
    }

    [Theory]
    [InlineData("android")]
    [InlineData("IOS")]
    [InlineData("Web")]
    [InlineData("windows")]
    public async Task Plataformas_da_lista_devem_ser_aceitas(string plataforma)
    {
        var dispositivos = new DispositivosEmMemoria();
        var servico = new DispositivoService(dispositivos, new UsuarioAtualFalso(PerfilUsuario.Motorista, motoristaId), unidade);

        await servico.RegistrarAsync(new RegistrarDispositivoRequest { Token = "token-1", Plataforma = plataforma });

        Assert.Equal(plataforma.ToLowerInvariant(), dispositivos.Todos.Single().Plataforma);
    }
}
