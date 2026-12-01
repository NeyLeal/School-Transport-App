using System.Net;
using System.Net.Sockets;

namespace SchoolTransport.API.Extensions;

public static class ChaveParticaoIp
{
    public const string SemEndereco = "sem-ip";

    public static string Obter(IPAddress? endereco)
    {
        if (endereco is null)
            return SemEndereco;

        if (endereco.IsIPv4MappedToIPv6)
            endereco = endereco.MapToIPv4();

        if (endereco.AddressFamily != AddressFamily.InterNetworkV6)
            return endereco.ToString();

        Span<byte> bytes = stackalloc byte[16];
        endereco.TryWriteBytes(bytes, out _);

        return "v6:" + Convert.ToHexString(bytes[..8]);
    }
}
