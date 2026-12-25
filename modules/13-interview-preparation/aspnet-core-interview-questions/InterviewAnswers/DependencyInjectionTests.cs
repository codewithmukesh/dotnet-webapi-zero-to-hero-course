using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;

namespace InterviewAnswers;

public class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
}

public class Reports(ShopContext db)
{
    public Task<int> CountAsync(CancellationToken ct) => db.Products.CountAsync(p => p.Name.Contains("9"), ct);
}

public sealed class DisposableService : IDisposable
{
    private readonly byte[] _data = new byte[100];
    public int Size => _data.Length;
    public void Dispose() { }
}

public static class DependencyInjectionTests
{
    public static Task ScopeValidationAsync()
    {
        foreach (var environment in new[] { "Development", "Staging", "Production" })
        {
            var builder = TestApp.CreateBuilder(environment);
            builder.Services.AddDbContext<ShopContext>(o => o.UseSqlite("Data Source=:memory:"));
            builder.Services.AddSingleton<Reports>();
            try
            {
                builder.Build();
                Console.WriteLine($"{environment}: Build() works, nothing is reported");
            }
            catch (AggregateException ex)
            {
                Console.WriteLine($"{environment}: {ex.InnerExceptions[0].InnerException?.Message ?? ex.Message}");
            }
        }

        return Task.CompletedTask;
    }

    public static async Task CaptiveDbContextAsync()
    {
        var file = Path.Combine(Path.GetTempPath(), $"interview-{Guid.NewGuid():N}.db");
        try
        {
            foreach (var lifetime in new[] { ServiceLifetime.Singleton, ServiceLifetime.Scoped })
            {
                var builder = TestApp.CreateBuilder();
                builder.Services.AddDbContext<ShopContext>(o => o.UseSqlite($"Data Source={file};Pooling=False"));
                builder.Services.Add(new ServiceDescriptor(typeof(Reports), typeof(Reports), lifetime));
                await using var app = builder.Build();

                await using (var scope = app.Services.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ShopContext>();
                    if (await db.Database.EnsureCreatedAsync())
                    {
                        db.Products.AddRange(Enumerable.Range(1, 5000).Select(i => new Product { Name = $"Product {i}" }));
                        await db.SaveChangesAsync();
                    }
                }

                var errors = new ConcurrentBag<string>();
                app.MapGet("/", async (Reports reports, CancellationToken ct) =>
                {
                    try
                    {
                        return Results.Ok(await reports.CountAsync(ct));
                    }
                    catch (Exception ex)
                    {
                        errors.Add(ex.Message.Split('.')[0]);
                        return Results.StatusCode(500);
                    }
                });

                using var client = await app.StartWithClientAsync();
                var responses = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => client.GetAsync("/")));
                Console.WriteLine($"{lifetime}: {responses.Count(r => !r.IsSuccessStatusCode)} of 100 failed");
                foreach (var group in errors.GroupBy(e => e).OrderByDescending(g => g.Count()).Take(1))
                    Console.WriteLine($"  most common error: {group.Key}");
                await app.StopAsync();
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    public static async Task DisposalAsync()
    {
        foreach (var useScopes in new[] { false, true })
        {
            var builder = TestApp.CreateBuilder();
            builder.Services.AddTransient<DisposableService>();
            await using var app = builder.Build();
            var references = Resolve(app.Services, useScopes);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Console.WriteLine($"{(useScopes ? "With a scope each" : "From app.Services")}: "
                + $"{references.Count(r => r.IsAlive)} of 10,000 still in memory");
        }
    }

    private static List<WeakReference> Resolve(IServiceProvider services, bool useScopes)
    {
        var references = new List<WeakReference>();
        for (var i = 0; i < 10_000; i++)
        {
            using var scope = useScopes ? services.CreateScope() : null;
            references.Add(new WeakReference((scope?.ServiceProvider ?? services).GetRequiredService<DisposableService>()));
        }

        return references;
    }
}
