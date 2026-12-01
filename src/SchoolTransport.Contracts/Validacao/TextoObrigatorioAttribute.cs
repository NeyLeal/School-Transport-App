using System.ComponentModel.DataAnnotations;

namespace SchoolTransport.Contracts.Validacao;

[AttributeUsage(AttributeTargets.Property)]
public sealed class TextoObrigatorioAttribute(int tamanhoMaximo, string rotulo) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var membros = validationContext.MemberName is null ? null : new[] { validationContext.MemberName };
        var texto = (value as string)?.Trim();

        if (string.IsNullOrEmpty(texto))
            return new ValidationResult($"Informe {rotulo}.", membros);

        if (texto.Length > tamanhoMaximo)
            return new ValidationResult($"{Capitalizar(rotulo)} deve ter no máximo {tamanhoMaximo} caracteres.", membros);

        if (TextoSeguro.ContemCaractereInseguro(texto))
            return new ValidationResult($"{Capitalizar(rotulo)} contém caracteres inválidos.", membros);

        return ValidationResult.Success;
    }

    private static string Capitalizar(string texto) => char.ToUpperInvariant(texto[0]) + texto[1..];
}
