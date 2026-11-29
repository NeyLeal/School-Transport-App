using SchoolTransport.Application.Common;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests.TempoReal;

public class AutorizacaoTempoRealServiceTests
{
    private readonly VinculosFake _vinculos = new();

    [Theory]
    [InlineData(PerfilUsuario.Admin)]
    [InlineData((PerfilUsuario)99)]
    public async Task Perfil_sem_acesso_ao_tempo_real_e_negado_sem_consultar_o_banco(PerfilUsuario perfil)
    {
        var servico = new AutorizacaoTempoRealService(_vinculos);

        var acesso = await servico.AutorizarAsync(Guid.NewGuid(), perfil, Guid.NewGuid(), null);

        Assert.Null(acesso);
        Assert.Equal(0, _vinculos.Consultas);
    }

    [Fact]
    public async Task Motorista_recebe_somente_o_proprio_grupo()
    {
        var motoristaId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(motoristaId, null, []);
        var servico = new AutorizacaoTempoRealService(_vinculos);

        var acesso = await servico.AutorizarAsync(Guid.NewGuid(), PerfilUsuario.Motorista, motoristaId, null);

        Assert.Equal(motoristaId, acesso!.MotoristaId);
        Assert.Empty(acesso.AlunoIds);
    }

    [Fact]
    public async Task Responsavel_sem_claim_e_negado()
    {
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, Guid.NewGuid(), [Guid.NewGuid()]);
        var servico = new AutorizacaoTempoRealService(_vinculos);

        var acesso = await servico.AutorizarAsync(Guid.NewGuid(), PerfilUsuario.Responsavel, null, null);

        Assert.Null(acesso);
    }

    [Fact]
    public async Task Ajudante_sem_claim_de_motorista_e_negado()
    {
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(Guid.NewGuid(), null, []);
        var servico = new AutorizacaoTempoRealService(_vinculos);

        var acesso = await servico.AutorizarAsync(Guid.NewGuid(), PerfilUsuario.Ajudante, null, null);

        Assert.Null(acesso);
    }

    [Fact]
    public async Task Responsavel_sem_alunos_vinculados_conecta_sem_grupos()
    {
        var responsavelId = Guid.NewGuid();
        _vinculos.Resposta = (_, _) => new VinculoTempoReal(null, responsavelId, []);
        var servico = new AutorizacaoTempoRealService(_vinculos);

        var acesso = await servico.AutorizarAsync(Guid.NewGuid(), PerfilUsuario.Responsavel, null, responsavelId);

        Assert.NotNull(acesso);
        Assert.Empty(acesso.AlunoIds);
        Assert.Null(acesso.MotoristaId);
    }
}
