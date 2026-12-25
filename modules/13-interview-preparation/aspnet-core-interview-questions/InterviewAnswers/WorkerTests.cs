using System.Diagnostics;

namespace InterviewAnswers;

public static class WorkerTests
{
    public static async Task RunAsync()
    {
        await using (var app = Build<FailingWorker>())
        {
            try
            {
                await app.RunAsync();
                Console.WriteLine("Worker throws after startup: the app stops and RunAsync() returns normally");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Worker throws after startup: the app stops and RunAsync() throws {ex.GetType().Name}");
            }
        }

        await using (var app = Build<BlockingWorker>())
        {
            var watch = Stopwatch.StartNew();
            await app.StartAsync();
            Console.WriteLine($"Worker blocks for 2 seconds: the app started after {watch.ElapsedMilliseconds} ms");
            await app.StopAsync();
        }

        await using (var app = Build<TimeoutWorker>())
        {
            await app.StartAsync();
            await Task.Delay(1000);
            var stopping = app.Lifetime.ApplicationStopping.IsCancellationRequested;
            Console.WriteLine($"Worker with a timeout in its loop: {TimeoutWorker.Rounds} rounds, app still running: {!stopping}");
            await app.StopAsync();
        }
    }

    private static WebApplication Build<TWorker>() where TWorker : class, IHostedService
    {
        var builder = TestApp.CreateBuilder();
        builder.Services.AddHostedService<TWorker>();
        return builder.Build();
    }
}

public class FailingWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(300, stoppingToken);
        throw new InvalidOperationException("The worker failed");
    }
}

public class BlockingWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Thread.Sleep(2000); // synchronous work before the first await
        await Task.Yield();
    }
}

public class TimeoutWorker : BackgroundService
{
    public static int Rounds { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Rounds++;
                using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(10));
                await Task.Delay(1000, timeout.Token); // ends with an OperationCanceledException
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Log it here. The next round still runs.
            }
        }
    }
}
