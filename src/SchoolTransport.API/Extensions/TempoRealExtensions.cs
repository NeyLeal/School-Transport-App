using Microsoft.AspNetCore.SignalR;
using SchoolTransport.API.Hubs;
using SchoolTransport.Contracts.Viagens;

namespace SchoolTransport.API.Extensions;

public static class TempoRealExtensions
{
    public static HubEndpointConventionBuilder MapHubViagens(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHub<ViagensHub>($"/{TempoRealViagens.Rota}", options => options.CloseOnAuthenticationExpiration = true);
}
