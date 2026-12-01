using System.Reflection;
using SchoolTransport.Application.Alunos;
using SchoolTransport.Application.Common;
using SchoolTransport.Application.Motoristas;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests.TempoReal;

public class EncerramentoPosCommitTests
{
    private readonly List<string> _eventos = [];

    private class UnidadeDeTrabalhoFake(List<string> eventos) : IUnitOfWork
    {
        public Task SalvarAsync(CancellationToken cancellationToken = default)
        {
            eventos.Add("commit");
            return Task.CompletedTask;
        }
    }

    private class ControleFake(List<string> eventos) : IControleConexoesTempoReal
    {
        public List<Guid> UsuariosEncerrados { get; } = [];
        public List<(Guid UsuarioId, Guid AlunoId)> AlunosRemovidos { get; } = [];

        public Task EncerrarConexoesDoUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        {
            eventos.Add("encerrar");
            UsuariosEncerrados.Add(usuarioId);
            return Task.CompletedTask;
        }

        public Task RemoverAlunoDosGruposAsync(Guid usuarioId, Guid alunoId, CancellationToken cancellationToken = default)
        {
            eventos.Add("remover-grupo");
            AlunosRemovidos.Add((usuarioId, alunoId));
            return Task.CompletedTask;
        }
    }

    private class UsuarioAtualFake(Guid motoristaId) : IUsuarioAtual
    {
        public Guid UsuarioId => Guid.NewGuid();
        public PerfilUsuario Perfil => PerfilUsuario.Motorista;
        public Guid MotoristaId => motoristaId;
        public Guid? ResponsavelId => null;
    }

    private class MotoristasFake(Motorista motorista) : IMotoristaRepository
    {
        public Task<Motorista?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(motorista);
        public Task<Motorista?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
        public Task<Motorista?> ObterPorUsuarioDoAjudanteAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
        public Task AdicionarAsync(Motorista motorista, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class UsuariosFake(Usuario? usuario) : IUsuarioRepository
    {
        public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(usuario);
        public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(usuario);
        public Task<bool> EmailEmUsoAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remover(Usuario usuario)
        {
        }

        public Task<bool> RegistrarFalhaLoginAsync(Usuario usuario, DateTime agoraUtc, PoliticaBloqueioLogin politica, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task ZerarFalhasLoginAsync(Usuario usuario, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class AlunosFake(Aluno aluno) : IAlunoRepository
    {
        public Task<List<Aluno>> ListarAsync(Guid motoristaId, bool incluirInativos, CancellationToken cancellationToken = default) => Task.FromResult(new List<Aluno>());
        public Task<List<Aluno>> ListarPorResponsavelAsync(Guid responsavelId, CancellationToken cancellationToken = default) => Task.FromResult(new List<Aluno>());
        public Task<Aluno?> ObterAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Aluno?>(aluno);
        public Task AdicionarAsync(Aluno aluno, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task Remover_ajudante_com_acesso_encerra_as_conexoes_depois_do_commit()
    {
        var motorista = new Motorista(Guid.NewGuid(), "Carlos", "12345678900", "11999999999");
        var ajudante = motorista.AdicionarAjudante("Bia", "11988887777");
        var usuario = new Usuario("Bia", "bia@exemplo.com", "hash", PerfilUsuario.Ajudante);
        motorista.LiberarAcessoAjudante(ajudante.Id, usuario.Id);
        var controle = new ControleFake(_eventos);
        var servico = new AjudanteService(
            new MotoristasFake(motorista),
            new UsuariosFake(usuario),
            null!,
            new UsuarioAtualFake(motorista.Id),
            new UnidadeDeTrabalhoFake(_eventos),
            controle);

        await servico.RemoverAsync(ajudante.Id);

        Assert.Equal(["commit", "encerrar"], _eventos);
        Assert.Equal([usuario.Id], controle.UsuariosEncerrados);
    }

    [Fact]
    public async Task Remover_ajudante_sem_acesso_nao_encerra_conexoes()
    {
        var motorista = new Motorista(Guid.NewGuid(), "Carlos", "12345678900", "11999999999");
        var ajudante = motorista.AdicionarAjudante("Bia", "11988887777");
        var controle = new ControleFake(_eventos);
        var servico = new AjudanteService(
            new MotoristasFake(motorista),
            new UsuariosFake(null),
            null!,
            new UsuarioAtualFake(motorista.Id),
            new UnidadeDeTrabalhoFake(_eventos),
            controle);

        await servico.RemoverAsync(ajudante.Id);

        Assert.Equal(["commit"], _eventos);
        Assert.Empty(controle.UsuariosEncerrados);
    }

    [Fact]
    public async Task Desvincular_responsavel_retira_so_o_grupo_do_aluno_depois_do_commit()
    {
        var motoristaId = Guid.NewGuid();
        var usuarioDoResponsavel = Guid.NewGuid();
        var responsavel = new Responsavel(motoristaId, "Ana", "11977776666", "ana@exemplo.com");
        responsavel.VincularUsuario(usuarioDoResponsavel);
        var aluno = new Aluno(motoristaId, Guid.NewGuid(), "Leo", null, 100m, "Rua A", "Rua B");
        var vinculo = aluno.VincularResponsavel(responsavel.Id, ParentescoResponsavel.Mae);
        typeof(AlunoResponsavel).GetProperty(nameof(AlunoResponsavel.Responsavel))!.SetValue(vinculo, responsavel);
        var controle = new ControleFake(_eventos);
        var servico = new AlunoService(
            new AlunosFake(aluno),
            null!,
            null!,
            new UsuarioAtualFake(motoristaId),
            new UnidadeDeTrabalhoFake(_eventos),
            controle,
            new RelogioFixo(new DateOnly(2026, 12, 1)));

        await servico.DesvincularResponsavelAsync(aluno.Id, responsavel.Id);

        Assert.Equal(["commit", "remover-grupo"], _eventos);
        Assert.Equal([(usuarioDoResponsavel, aluno.Id)], controle.AlunosRemovidos);
        Assert.Empty(controle.UsuariosEncerrados);
    }

    [Fact]
    public async Task Desvincular_responsavel_sem_acesso_nao_mexe_em_conexoes()
    {
        var motoristaId = Guid.NewGuid();
        var responsavel = new Responsavel(motoristaId, "Ana", "11977776666", "ana@exemplo.com");
        var aluno = new Aluno(motoristaId, Guid.NewGuid(), "Leo", null, 100m, "Rua A", "Rua B");
        var vinculo = aluno.VincularResponsavel(responsavel.Id, ParentescoResponsavel.Mae);
        typeof(AlunoResponsavel).GetProperty(nameof(AlunoResponsavel.Responsavel))!.SetValue(vinculo, responsavel);
        var controle = new ControleFake(_eventos);
        var servico = new AlunoService(
            new AlunosFake(aluno),
            null!,
            null!,
            new UsuarioAtualFake(motoristaId),
            new UnidadeDeTrabalhoFake(_eventos),
            controle,
            new RelogioFixo(new DateOnly(2026, 12, 1)));

        await servico.DesvincularResponsavelAsync(aluno.Id, responsavel.Id);

        Assert.Equal(["commit"], _eventos);
    }
}
