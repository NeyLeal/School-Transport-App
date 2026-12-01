using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SchoolTransport.API.Extensions;
using SchoolTransport.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;

namespace SchoolTransport.UnitTests.Api;

public class BordaTests
{
    private static IConfiguration Configuracao(params (string Chave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.Select(x => new KeyValuePair<string, string?>(x.Chave, x.Valor)))
            .Build();

    private static HttpContext ContextoComIp(string? ip)
    {
        var contexto = new DefaultHttpContext();
        contexto.Connection.RemoteIpAddress = ip is null ? null : IPAddress.Parse(ip);
        return contexto;
    }

    [Theory]
    [InlineData("*")]
    [InlineData("")]
    [InlineData("api.exemplo.com;*")]
    public void Hosts_invalidos_fora_de_desenvolvimento_devem_impedir_o_inicio(string hosts)
    {
        var configuracao = Configuracao(("AllowedHosts", hosts));

        Assert.Throws<InvalidOperationException>(() => configuracao.ValidarHostsPermitidos(false));
    }

    [Fact]
    public void Hosts_ausentes_fora_de_desenvolvimento_devem_impedir_o_inicio()
    {
        Assert.Throws<InvalidOperationException>(() => Configuracao().ValidarHostsPermitidos(false));
    }

    [Fact]
    public void Hosts_explicitos_fora_de_desenvolvimento_devem_ser_aceitos()
    {
        Configuracao(("AllowedHosts", "api.exemplo.com;painel.exemplo.com")).ValidarHostsPermitidos(false);
    }

    [Fact]
    public void Em_desenvolvimento_a_validacao_de_hosts_nao_deve_bloquear()
    {
        Configuracao().ValidarHostsPermitidos(true);
    }

    [Fact]
    public void Proxies_devem_vir_somente_da_configuracao()
    {
        var configuracao = Configuracao(
            ("ForwardedHeaders:ProxiesConfiaveis:0", "10.0.0.1"),
            ("ForwardedHeaders:ProxiesConfiaveis:1", "172.16.0.0/12"));

        var proxies = configuracao.LerProxiesConfiaveis();

        Assert.Equal(["10.0.0.1", "172.16.0.0/12"], proxies);
        Assert.Empty(Configuracao().LerProxiesConfiaveis());
    }

    [Fact]
    public void Proxy_invalido_deve_impedir_o_inicio()
    {
        var opcoes = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions();

        Assert.Throws<InvalidOperationException>(() => opcoes.AplicarProxiesConfiaveis(["nao-e-ip"]));
    }

    [Fact]
    public void Encaminhamento_deve_usar_somente_for_e_proto_com_limite_de_um_salto()
    {
        var opcoes = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions();

        opcoes.AplicarProxiesConfiaveis(["10.0.0.1", "172.16.0.0/12"]);

        Assert.Equal(Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto, opcoes.ForwardedHeaders);
        Assert.Equal(1, opcoes.ForwardLimit);
        Assert.Single(opcoes.KnownProxies);
        Assert.Single(opcoes.KnownIPNetworks);
    }

    private static async Task<IPAddress?> IpDepoisDoPipelineAsync(IConfiguration configuracao, string origem, string forjado)
    {
        var servicos = new ServiceCollection();
        servicos.AddLogging();
        servicos.AddBorda(configuracao);
        var app = new ApplicationBuilder(servicos.BuildServiceProvider());
        app.UseEncaminhamentoConfiavel(configuracao);

        var pipeline = app.Build();
        var contexto = ContextoComIp(origem);
        contexto.Request.Headers["X-Forwarded-For"] = forjado;
        contexto.Request.Headers["X-Forwarded-Host"] = "forjado.exemplo.com";
        contexto.Request.Host = new HostString("api.exemplo.com");

        await pipeline(contexto);

        return contexto.Connection.RemoteIpAddress;
    }

    [Fact]
    public async Task Sem_proxy_configurado_o_x_forwarded_for_forjado_deve_ser_ignorado()
    {
        var ip = await IpDepoisDoPipelineAsync(Configuracao(), "192.0.2.9", "203.0.113.5");

        Assert.Equal(IPAddress.Parse("192.0.2.9"), ip);
    }

    [Fact]
    public async Task Origem_nao_confiavel_nao_deve_trocar_o_ip_do_cliente()
    {
        var configuracao = Configuracao(("ForwardedHeaders:ProxiesConfiaveis:0", "10.0.0.1"));

        var ip = await IpDepoisDoPipelineAsync(configuracao, "192.0.2.9", "203.0.113.5");

        Assert.Equal(IPAddress.Parse("192.0.2.9"), ip);
    }

    [Fact]
    public async Task Proxy_confiavel_deve_informar_o_ip_do_cliente_sem_aceitar_host_encaminhado()
    {
        var configuracao = Configuracao(("ForwardedHeaders:ProxiesConfiaveis:0", "10.0.0.1"));

        var ip = await IpDepoisDoPipelineAsync(configuracao, "10.0.0.1", "203.0.113.5");

        Assert.Equal(IPAddress.Parse("203.0.113.5"), ip);
    }

    [Fact]
    public void Ipv6_do_mesmo_prefixo_64_deve_dividir_a_mesma_chave()
    {
        var primeira = ChaveParticaoIp.Obter(IPAddress.Parse("2001:db8:1:2:aaaa:bbbb:cccc:dddd"));
        var segunda = ChaveParticaoIp.Obter(IPAddress.Parse("2001:db8:1:2:1111:2222:3333:4444"));
        var outraRede = ChaveParticaoIp.Obter(IPAddress.Parse("2001:db8:1:3::1"));

        Assert.Equal(primeira, segunda);
        Assert.NotEqual(primeira, outraRede);
    }

    [Fact]
    public void Ipv4_mapeado_em_ipv6_deve_usar_a_chave_do_ipv4()
    {
        Assert.Equal("203.0.113.5", ChaveParticaoIp.Obter(IPAddress.Parse("::ffff:203.0.113.5")));
        Assert.Equal(ChaveParticaoIp.SemEndereco, ChaveParticaoIp.Obter(null));
    }

    [Fact]
    public void Limite_do_login_deve_rejeitar_acima_do_permitido_com_retry_after()
    {
        var opcoes = new LimiteRequisicoesOptions();
        using var limitador = PartitionedRateLimiter.Create<HttpContext, string>(
            contexto => LimiteRequisicoesExtensions.Particionar(contexto, opcoes.Login));
        var contexto = ContextoComIp("203.0.113.5");

        for (var i = 0; i < opcoes.Login.Limite; i++)
            Assert.True(limitador.AttemptAcquire(contexto).IsAcquired);

        var rejeitada = limitador.AttemptAcquire(contexto);

        Assert.False(rejeitada.IsAcquired);
        Assert.True(rejeitada.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter));
        Assert.True(retryAfter > TimeSpan.Zero);
    }

    [Fact]
    public void Limite_do_registro_deve_ser_de_cinco_por_hora()
    {
        var opcoes = new LimiteRequisicoesOptions();
        using var limitador = PartitionedRateLimiter.Create<HttpContext, string>(
            contexto => LimiteRequisicoesExtensions.Particionar(contexto, opcoes.Registro));
        var contexto = ContextoComIp("203.0.113.5");

        for (var i = 0; i < 5; i++)
            Assert.True(limitador.AttemptAcquire(contexto).IsAcquired);

        Assert.False(limitador.AttemptAcquire(contexto).IsAcquired);
    }

    [Fact]
    public void Ips_diferentes_nao_devem_dividir_o_limite_e_o_mesmo_prefixo_ipv6_deve()
    {
        var opcoes = new LimiteRequisicoesOptions();
        using var limitador = PartitionedRateLimiter.Create<HttpContext, string>(
            contexto => LimiteRequisicoesExtensions.Particionar(contexto, opcoes.Registro));

        for (var i = 0; i < 5; i++)
            limitador.AttemptAcquire(ContextoComIp("203.0.113.5"));

        Assert.True(limitador.AttemptAcquire(ContextoComIp("203.0.113.6")).IsAcquired);

        for (var i = 0; i < 5; i++)
            limitador.AttemptAcquire(ContextoComIp("2001:db8:1:2:aaaa::1"));

        Assert.False(limitador.AttemptAcquire(ContextoComIp("2001:db8:1:2:bbbb::2")).IsAcquired);
    }

    [Fact]
    public void Ip_nulo_deve_cair_numa_particao_comum_com_limite()
    {
        var opcoes = new LimiteRequisicoesOptions();
        using var limitador = PartitionedRateLimiter.Create<HttpContext, string>(
            contexto => LimiteRequisicoesExtensions.Particionar(contexto, opcoes.Registro));

        for (var i = 0; i < 5; i++)
            limitador.AttemptAcquire(ContextoComIp(null));

        Assert.False(limitador.AttemptAcquire(ContextoComIp(null)).IsAcquired);
    }

    [Fact]
    public void Politica_refresh_deve_ter_o_padrao_de_vinte_por_minuto()
    {
        var opcoes = new LimiteRequisicoesOptions();

        Assert.Equal(20, opcoes.Refresh.Limite);
        Assert.Equal(60, opcoes.Refresh.JanelaSegundos);
        Assert.Equal("refresh", PoliticasLimite.Refresh);
    }

    [Fact]
    public void Configuracao_de_limite_invalida_deve_ser_recusada()
    {
        var validador = new ValidadorLimiteRequisicoesOptions();
        var opcoes = new LimiteRequisicoesOptions { Login = new JanelaLimiteOptions { Limite = 0, JanelaSegundos = 60 } };

        Assert.True(validador.Validate(null, opcoes).Failed);
        Assert.True(validador.Validate(null, new LimiteRequisicoesOptions()).Succeeded);
    }

    [Fact]
    public void Configuracao_de_bloqueio_invalida_deve_ser_recusada()
    {
        var validador = new ValidadorBloqueioLoginOptions();

        Assert.True(validador.Validate(null, new BloqueioLoginOptions()).Succeeded);
        Assert.True(validador.Validate(null, new BloqueioLoginOptions { MaximoFalhas = 0 }).Failed);
        Assert.True(validador.Validate(null, new BloqueioLoginOptions { JanelaInicialMinutos = 30, TetoMinutos = 10 }).Failed);
        Assert.True(validador.Validate(null, new BloqueioLoginOptions { ReiniciarAposHoras = 0 }).Failed);
    }

    [Fact]
    public void Hsts_deve_exigir_pelo_menos_um_ano()
    {
        var validador = new ValidadorHstsConfiguracaoOptions();

        Assert.True(validador.Validate(null, new HstsConfiguracaoOptions()).Succeeded);
        Assert.True(validador.Validate(null, new HstsConfiguracaoOptions { MaxAgeDias = 30 }).Failed);
    }

    [Fact]
    public void Hsts_deve_incluir_subdominios_sem_preload()
    {
        var servicos = new ServiceCollection();
        servicos.AddBorda(Configuracao());
        using var provedor = servicos.BuildServiceProvider();

        var hsts = provedor.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.HttpsPolicy.HstsOptions>>().Value;

        Assert.Equal(TimeSpan.FromDays(365), hsts.MaxAge);
        Assert.True(hsts.IncludeSubDomains);
        Assert.False(hsts.Preload);
    }

    [Fact]
    public async Task Cabecalhos_seguros_devem_ser_adicionados_a_resposta()
    {
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        app.UseCabecalhosSeguros();
        var contexto = new DefaultHttpContext();

        await app.Build()(contexto);

        Assert.Equal("nosniff", contexto.Response.Headers.XContentTypeOptions.ToString());
        Assert.Equal("no-referrer", contexto.Response.Headers["Referrer-Policy"].ToString());
    }

    [Fact]
    public async Task Prontidao_com_banco_fora_deve_ser_nao_saudavel_sem_detalhes()
    {
        var opcoes = new DbContextOptionsBuilder<SchoolTransportDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=x;User Id=u;Password=p;Connect Timeout=1;Encrypt=False")
            .Options;
        await using var contexto = new SchoolTransportDbContext(opcoes);
        var verificacao = new BancoHealthCheck(contexto, NullLogger<BancoHealthCheck>.Instance);

        var resultado = await verificacao.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, resultado.Status);
        Assert.Null(resultado.Exception);
        Assert.Null(resultado.Description);
        Assert.Empty(resultado.Data);
    }
}
