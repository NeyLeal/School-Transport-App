namespace SchoolTransport.Domain.Exceptions;

public class DomainException(string message, string? codigo = null) : Exception(message)
{
    public string? Codigo { get; } = codigo;
}
