using System.Collections.Concurrent;

namespace InterviewAnswers;

public static class HttpClientTests
{
    public static async Task RunAsync()
    {
        const int calls = 1000;
        var connections = new ConcurrentDictionary<string, bool>();
        await using var app = TestApp.CreateBuilder().Build();
        app.MapGet("/", (HttpContext context) =>
        {
            connections.TryAdd(context.Connection.Id, true);
            return "ok";
        });
        await app.StartAsync();
        var address = app.Address();

        for (var i = 0; i < calls; i++)
        {
            using var client = new HttpClient();
            await client.GetStringAsync(address);
        }

        Console.WriteLine($"New HttpClient for each of {calls} calls: {connections.Count} connections");

        connections.Clear();
        var services = new ServiceCollection();
        services.AddHttpClient();
        await using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        for (var i = 0; i < calls; i++)
        {
            using var client = factory.CreateClient();
            await client.GetStringAsync(address);
        }

        Console.WriteLine($"IHttpClientFactory for {calls} calls: {connections.Count} connection(s)");
        await app.StopAsync();
    }
}
