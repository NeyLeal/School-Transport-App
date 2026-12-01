using Microsoft.Extensions.Logging;

namespace SchoolTransport.UnitTests.Logs;

internal sealed record EntradaDeLog(LogLevel Nivel, string Template, string Texto, IReadOnlyList<object?> Argumentos, Exception? Excecao)
{
    public string Tudo => Template + "|" + Texto + "|" + string.Join("|", Argumentos);
}

internal sealed class LogDeTeste<T> : ILogger<T>
{
    public List<EntradaDeLog> Entradas { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var pares = state as IReadOnlyList<KeyValuePair<string, object?>> ?? [];
        var template = pares.FirstOrDefault(p => p.Key == "{OriginalFormat}").Value?.ToString() ?? string.Empty;
        var argumentos = pares.Where(p => p.Key != "{OriginalFormat}").Select(p => p.Value).ToList();
        Entradas.Add(new EntradaDeLog(logLevel, template, formatter(state, exception) + exception, argumentos, exception));
    }
}

internal static class Sentinelas
{
    public const string Nome = "Fulano Teste";
    public const string Telefone = "11999990000";
    public const string Email = "fulano@teste.com";
    public const string Endereco = "Rua Sentinela 1";
    public const string Token = "tok-sentinela";
    public const string Titulo = "Titulo Sentinela";
    public const string Mensagem = "Fulano Teste embarcou as 07:12";

    public static readonly string[] Todas = [Nome, Telefone, Email, Endereco, Token, Titulo, Mensagem, "Sentinela"];

    public static void NaoContem(IEnumerable<EntradaDeLog> entradas)
    {
        var lista = entradas.ToList();
        Assert.NotEmpty(lista);
        foreach (var entrada in lista)
        {
            Assert.Null(entrada.Excecao);
            foreach (var sentinela in Todas)
                Assert.DoesNotContain(sentinela, entrada.Tudo, StringComparison.OrdinalIgnoreCase);

            Assert.All(entrada.Argumentos, argumento =>
                Assert.True(argumento is null or Guid or int or long or Enum or string, $"Argumento de tipo inesperado: {argumento?.GetType()}"));
        }
    }
}
