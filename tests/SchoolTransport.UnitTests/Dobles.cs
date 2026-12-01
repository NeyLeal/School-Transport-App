using SchoolTransport.Application.Common;
using SchoolTransport.Application.Viagens;
using SchoolTransport.Contracts.Viagens;
using SchoolTransport.Domain.Common;
using SchoolTransport.Domain.Entities;
using SchoolTransport.Domain.Enums;

namespace SchoolTransport.UnitTests;

internal sealed class RelogioFixo(DateOnly hoje) : IRelogio
{
    public DateTime Agora => hoje.ToDateTime(new TimeOnly(8, 0));
    public DateOnly Hoje => hoje;
}

internal sealed class UsuarioAtualFalso(PerfilUsuario perfil, Guid motoristaId, Guid? responsavelId = null) : IUsuarioAtual
{
    public Guid UsuarioId { get; } = Guid.NewGuid();
    public PerfilUsuario Perfil => perfil;
    public Guid MotoristaId => motoristaId;
    public Guid? ResponsavelId => responsavelId;
}

internal sealed class UnidadeContadora : IUnitOfWork
{
    public int Gravacoes { get; private set; }

    public Task SalvarAsync(CancellationToken cancellationToken = default)
    {
        Gravacoes++;
        return Task.CompletedTask;
    }
}

internal sealed class ControleConexoesFalso : IControleConexoesTempoReal
{
    public Task EncerrarConexoesDoUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RemoverAlunoDosGruposAsync(Guid usuarioId, Guid alunoId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class AlunosFalso(params Aluno[] alunos) : IAlunoRepository
{
    public Task<List<Aluno>> ListarAsync(Guid motoristaId, bool incluirInativos, CancellationToken cancellationToken = default) =>
        Task.FromResult(alunos.Where(a => a.MotoristaId == motoristaId).ToList());

    public Task<List<Aluno>> ListarPorResponsavelAsync(Guid responsavelId, CancellationToken cancellationToken = default) =>
        Task.FromResult(alunos.Where(a => a.Responsaveis.Any(r => r.ResponsavelId == responsavelId)).ToList());

    public Task<Aluno?> ObterAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(alunos.FirstOrDefault(a => a.Id == id));

    public Task AdicionarAsync(Aluno aluno, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class EscolasFalso(params Escola[] escolas) : IEscolaRepository
{
    public Task<List<Escola>> ListarAsync(Guid motoristaId, CancellationToken cancellationToken = default) =>
        Task.FromResult(escolas.ToList());

    public Task<Escola?> ObterAsync(Guid motoristaId, Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(escolas.FirstOrDefault(e => e.MotoristaId == motoristaId && e.Id == id));

    public Task AdicionarAsync(Escola escola, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class ResponsaveisFalsoSimples(params Responsavel[] responsaveis) : IResponsavelRepository
{
    public Task<List<Responsavel>> ListarAsync(Guid motoristaId, CancellationToken cancellationToken = default) =>
        Task.FromResult(responsaveis.ToList());

    public Task<Responsavel?> ObterAsync(Guid motoristaId, Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(responsaveis.FirstOrDefault(r => r.MotoristaId == motoristaId && r.Id == id));

    public Task<Responsavel?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
        Task.FromResult(responsaveis.FirstOrDefault(r => r.UsuarioId == usuarioId));

    public Task AdicionarAsync(Responsavel responsavel, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class ViagensFalso : IViagemRepository
{
    public List<ViagemAluno> Adicionadas { get; } = [];

    public Task<List<ViagemAluno>> ListarPorDataAsync(Guid motoristaId, DateOnly data, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<ViagemAluno>());

    public Task<List<ViagemAluno>> ListarPorAlunosAsync(IEnumerable<Guid> alunoIds, DateOnly data, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<ViagemAluno>());

    public Task<ViagemAluno?> ObterAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult<ViagemAluno?>(null);

    public Task<ViagemAluno?> ObterPorAlunoEDataAsync(Guid alunoId, DateOnly data, CancellationToken cancellationToken = default) =>
        Task.FromResult(Adicionadas.FirstOrDefault(v => v.AlunoId == alunoId && v.Data == data));

    public Task<HashSet<Guid>> AlunosComViagemAsync(Guid motoristaId, DateOnly data, CancellationToken cancellationToken = default) =>
        Task.FromResult(new HashSet<Guid>());

    public Task AdicionarAsync(ViagemAluno viagem, CancellationToken cancellationToken = default)
    {
        Adicionadas.Add(viagem);
        return Task.CompletedTask;
    }

    public Task AdicionarVariasAsync(IEnumerable<ViagemAluno> viagens, CancellationToken cancellationToken = default)
    {
        Adicionadas.AddRange(viagens);
        return Task.CompletedTask;
    }
}

internal sealed class MotoristasVazio : IMotoristaRepository
{
    public Task<Motorista?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
    public Task<Motorista?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
    public Task<Motorista?> ObterPorUsuarioDoAjudanteAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
    public Task AdicionarAsync(Motorista motorista, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class PublicadorFalso : IPublicadorViagens
{
    public int Publicacoes { get; private set; }

    public Task ViagemAtualizadaAsync(Guid motoristaId, ViagemResponse viagem, CancellationToken cancellationToken = default)
    {
        Publicacoes++;
        return Task.CompletedTask;
    }
}

internal sealed class HasherDireto : ISenhaHasher
{
    public string HashInexistente => "hash:__inexistente__";
    public string Gerar(string senha) => "hash:" + senha;
    public bool Verificar(string senha, string hash) => hash == "hash:" + senha;
}

internal sealed class UsuariosEmMemoria : IUsuarioRepository
{
    public List<Usuario> Todos { get; } = [];

    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(Todos.FirstOrDefault(x => x.Email == email));

    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Todos.FirstOrDefault(x => x.Id == id));

    public Task<bool> EmailEmUsoAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult(Todos.Any(x => x.Email == email));

    public Task AdicionarAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        Todos.Add(usuario);
        return Task.CompletedTask;
    }

    public void Remover(Usuario usuario) => Todos.Remove(usuario);

    public Task<bool> RegistrarFalhaLoginAsync(Usuario usuario, DateTime agoraUtc, PoliticaBloqueioLogin politica, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task ZerarFalhasLoginAsync(Usuario usuario, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class MotoristaRepositorioUnico(Motorista motorista) : IMotoristaRepository
{
    public Task<Motorista?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(motorista);
    public Task<Motorista?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
    public Task<Motorista?> ObterPorUsuarioDoAjudanteAsync(Guid usuarioId, CancellationToken cancellationToken = default) => Task.FromResult<Motorista?>(null);
    public Task AdicionarAsync(Motorista motorista, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class DispositivosEmMemoria : IDispositivoPushRepository
{
    public List<DispositivoPush> Todos { get; } = [];

    public Task<DispositivoPush?> ObterPorTokenAsync(string token, CancellationToken cancellationToken = default) =>
        Task.FromResult(Todos.FirstOrDefault(d => d.Token == token));

    public Task<List<DispositivoPush>> ListarPorUsuarioAsync(Guid usuarioId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Todos.Where(d => d.UsuarioId == usuarioId).ToList());

    public Task AdicionarAsync(DispositivoPush dispositivo, CancellationToken cancellationToken = default)
    {
        Todos.Add(dispositivo);
        return Task.CompletedTask;
    }

    public void Remover(DispositivoPush dispositivo) => Todos.Remove(dispositivo);
}
