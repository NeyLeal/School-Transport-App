using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace SchoolTransport.API.Extensions;

public static class LimitesApi
{
    public const long TamanhoMaximoCorpoBytes = 64 * 1024;

    public static void AplicarLimiteDeCorpo(this KestrelServerOptions kestrel) =>
        kestrel.Limits.MaxRequestBodySize = TamanhoMaximoCorpoBytes;
}
