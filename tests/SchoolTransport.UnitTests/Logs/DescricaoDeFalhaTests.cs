using SchoolTransport.Application.Common;

namespace SchoolTransport.UnitTests.Logs;

public class DescricaoDeFalhaTests
{
    private const string Sentinela = "Fulano Teste 11999990000";

    private static Exception Lancar(Exception excecao)
    {
        try
        {
            throw excecao;
        }
        catch (Exception capturada)
        {
            return capturada;
        }
    }

    [Fact]
    public void Deve_trazer_tipo_e_pilha_sem_a_mensagem_externa_nem_interna()
    {
        var interna = Lancar(new ArgumentException(Sentinela));
        var externa = Lancar(new InvalidOperationException(Sentinela, interna));

        var descricao = DescricaoDeFalha.De(externa);

        Assert.DoesNotContain(Sentinela, descricao);
        Assert.Contains(nameof(InvalidOperationException), descricao);
        Assert.Contains(nameof(ArgumentException), descricao);
        Assert.Contains(nameof(Lancar), descricao);
    }

    [Fact]
    public void Deve_ignorar_dados_da_excecao()
    {
        var excecao = Lancar(new InvalidOperationException("falha"));
        excecao.Data["pessoa"] = Sentinela;

        Assert.DoesNotContain(Sentinela, DescricaoDeFalha.De(excecao));
    }

    [Fact]
    public void Deve_limitar_a_cinco_niveis()
    {
        Exception excecao = new TimeoutException();
        for (var i = 0; i < 9; i++)
            excecao = new InvalidOperationException("n" + i, excecao);

        var descricao = DescricaoDeFalha.De(excecao);

        Assert.DoesNotContain(nameof(TimeoutException), descricao);
        Assert.Equal(4, descricao.Split(" <- ").Length - 1);
    }

    [Fact]
    public void Excecao_nula_nao_deve_lancar()
    {
        Assert.False(string.IsNullOrWhiteSpace(DescricaoDeFalha.De(null)));
    }

    [Fact]
    public void Excecao_sem_pilha_nao_deve_lancar()
    {
        Assert.Contains(nameof(InvalidOperationException), DescricaoDeFalha.De(new InvalidOperationException(Sentinela)));
    }
}
