using Microsoft.EntityFrameworkCore;
using SchoolTransport.API.Extensions;
using SchoolTransport.API.Services;
using SchoolTransport.Application;
using SchoolTransport.Application.Common;
using SchoolTransport.Application.Viagens;
using SchoolTransport.Infrastructure;
using SchoolTransport.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.AplicarLimiteDeCorpo();
});
builder.Configuration.ValidarHostsPermitidos(builder.Environment.IsDevelopment());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioAtualHttp>();
builder.Services.AddAutenticacaoJwt(builder.Configuration);
builder.Services.AddBorda(builder.Configuration);
builder.Services.AddBloqueioLogin(builder.Configuration);
builder.Services.AddLimiteRequisicoes(builder.Configuration);
builder.Services.AddSaude();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeExcecoes>();
builder.Services.AddOpenApiComJwt();
builder.Services.AddControllers().AddRespostaDeValidacaoSegura();
builder.Services.AddSignalR(options => options.EnableDetailedErrors = builder.Environment.IsDevelopment());
builder.Services.AddSingleton<RegistroConexoesViagens>();
builder.Services.AddSingleton<IControleConexoesTempoReal>(sp => sp.GetRequiredService<RegistroConexoesViagens>());
builder.Services.AddScoped<IPublicadorViagens, SignalRPublicadorViagens>();

var app = builder.Build();

app.UseEncaminhamentoConfiavel(app.Configuration);
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApiComSwaggerUi();

    if (app.Configuration.GetValue<bool>("Database:AplicarMigracoesAoIniciar"))
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SchoolTransportDbContext>().Database.MigrateAsync();
    }
}

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseHttpsRedirection();
app.UseCabecalhosSeguros();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHubViagens();
app.MapSaude();

app.Run();
