using System.ComponentModel.DataAnnotations;
using SchoolTransport.Contracts.Validacao;

namespace SchoolTransport.Contracts.Dispositivos;

public class RegistrarDispositivoRequest
{
    [TextoObrigatorio(LimitesContrato.TokenDispositivo, "o token do dispositivo")]
    public string Token { get; set; } = string.Empty;

    [TextoObrigatorio(LimitesContrato.Plataforma, "a plataforma")]
    public string Plataforma { get; set; } = string.Empty;
}

public class RemoverDispositivoRequest
{
    [Required(AllowEmptyStrings = true, ErrorMessage = "Informe o token do dispositivo.")]
    [StringLength(LimitesContrato.TokenDispositivo, ErrorMessage = "O token do dispositivo deve ter no máximo 512 caracteres.")]
    public string Token { get; set; } = string.Empty;
}

public static class CanaisNotificacao
{
    public const string Viagens = "viagens";
}
