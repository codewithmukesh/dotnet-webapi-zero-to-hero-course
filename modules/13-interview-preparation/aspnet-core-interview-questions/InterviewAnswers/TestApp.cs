using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace InterviewAnswers;

/// <summary>Creates small apps on a free local port.</summary>
public static class TestApp
{
    public static WebApplicationBuilder CreateBuilder(string environment = "Production")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        return builder;
    }

    public static Uri Address(this WebApplication app) =>
        new(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());

    public static async Task<HttpClient> StartWithClientAsync(this WebApplication app)
    {
        await app.StartAsync();
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = app.Address() };
    }
}
