using System.ComponentModel.DataAnnotations;

namespace SchoolTransport.Contracts.Validacao;

[AttributeUsage(AttributeTargets.Property)]
public sealed class EmailObrigatorioAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var membros = validationContext.MemberName is null ? null : new[] { validationContext.MemberName };
        var email = (value as string)?.Trim();

        if (string.IsNullOrEmpty(email))
            return new ValidationResult("Informe o e-mail.", membros);

        if (!TextoSeguro.EmailValido(email))
            return new ValidationResult("E-mail inválido.", membros);

        return ValidationResult.Success;
    }
}
