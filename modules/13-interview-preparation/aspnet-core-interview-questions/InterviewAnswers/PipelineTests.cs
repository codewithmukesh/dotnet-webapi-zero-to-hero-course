using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace InterviewAnswers;

public record Order(int Id);

public static class PipelineTests
{
    private const string Origin = "https://shop.example.com";

    public static async Task CorsOrderAsync()
    {
        foreach (var corsFirst in new[] { true, false })
        {
            var builder = TestApp.CreateBuilder();
            builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(Origin).AllowAnyHeader().AllowAnyMethod()));
            builder.Services.AddAuthentication("cookie").AddCookie("cookie", o => o.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            });
            builder.Services.AddAuthorization();
            await using var app = builder.Build();

            app.UseRouting();
            if (corsFirst) app.UseCors();
            app.UseAuthentication();
            app.UseAuthorization();
            if (!corsFirst) app.UseCors();
            app.MapGet("/", () => "ok").RequireAuthorization();

            using var client = await app.StartWithClientAsync();
            var preflight = new HttpRequestMessage(HttpMethod.Options, "/");
            preflight.Headers.Add("Origin", Origin);
            preflight.Headers.Add("Access-Control-Request-Method", "GET");
            var preflightResponse = await client.SendAsync(preflight);

            var get = new HttpRequestMessage(HttpMethod.Get, "/");
            get.Headers.Add("Origin", Origin);
            var response = await client.SendAsync(get);
            Console.WriteLine($"CORS {(corsFirst ? "first" : "last")}: preflight {(int)preflightResponse.StatusCode}, "
                + $"GET {(int)response.StatusCode}, CORS header: {response.Headers.Contains("Access-Control-Allow-Origin")}");
            await app.StopAsync();
        }
    }

    public static async Task FilterOrderAsync()
    {
        StageFilter.Stages.Clear();
        var builder = TestApp.CreateBuilder();
        builder.Services.AddControllers(o => o.Filters.Add(new StageFilter()));
        await using var app = builder.Build();
        app.MapControllers();
        using var client = await app.StartWithClientAsync();
        await client.GetAsync("/filter-order?id=1");
        Console.WriteLine(string.Join(" > ", StageFilter.Stages));
        await app.StopAsync();
    }

    public static async Task LateHttpContextReadsAsync()
    {
        // The longer an endpoint works, the more often the reused HttpContext is busy with another request.
        await LateReadsAsync(workMilliseconds: 0);
        await LateReadsAsync(workMilliseconds: 20);
    }

    private static async Task LateReadsAsync(int workMilliseconds)
    {
        const int requests = 3000;
        var results = new ConcurrentBag<string>();
        var lateReads = new ConcurrentBag<Task>();
        await using var app = TestApp.CreateBuilder().Build();
        app.MapGet("/{id:int}", async (int id, HttpContext context) =>
        {
            if (workMilliseconds > 0) await Task.Delay(workMilliseconds);
            lateReads.Add(Task.Run(async () =>
            {
                await Task.Delay(50); // the response is already sent
                try
                {
                    results.Add(context.Request.Path == $"/{id}" ? "own path" : "path of another request");
                }
                catch (Exception ex)
                {
                    results.Add(ex.GetType().Name);
                }
            }));
            return "ok";
        });

        using var client = await app.StartWithClientAsync();
        await Parallel.ForEachAsync(Enumerable.Range(1, requests), new ParallelOptions { MaxDegreeOfParallelism = 32 },
            async (id, ct) => await client.GetStringAsync($"/{id}", ct));
        await Task.WhenAll(lateReads);
        Console.WriteLine($"Endpoint works for {workMilliseconds} ms:");
        foreach (var group in results.GroupBy(r => r).OrderByDescending(g => g.Count()))
            Console.WriteLine($"  {group.Key}: {group.Count()} of {requests}");
        await app.StopAsync();
    }

    public static async Task CookieLoginAsync()
    {
        var builder = TestApp.CreateBuilder();
        builder.Services.AddAuthentication("cookie").AddCookie("cookie");
        builder.Services.AddAuthorization();
        builder.Services.AddControllers();
        await using var app = builder.Build();
        app.MapGet("/object", () => new Order(1)).RequireAuthorization();
        app.MapGet("/results", () => Results.Ok(new Order(1))).RequireAuthorization();
        app.MapGet("/typed", () => TypedResults.Ok(new Order(1))).RequireAuthorization();
        app.MapGet("/string", () => "ok").RequireAuthorization();
        app.MapPost("/body", (Order order) => Results.Ok(order)).RequireAuthorization();
        app.MapControllers();

        using var client = await app.StartWithClientAsync();
        foreach (var path in new[] { "/object", "/results", "/typed", "/string", "/api-controller", "/mvc-action" })
            Console.WriteLine($"GET {path}: {(int)(await client.GetAsync(path)).StatusCode}");
        Console.WriteLine($"POST /body: {(int)(await client.PostAsJsonAsync("/body", new Order(1))).StatusCode}");
        await app.StopAsync();
    }
}

public class StageFilter : IAuthorizationFilter, IResourceFilter, IActionFilter, IResultFilter
{
    public static List<string> Stages { get; } = [];

    public void OnAuthorization(AuthorizationFilterContext context) => Stages.Add("authorization");
    public void OnResourceExecuting(ResourceExecutingContext context) => Stages.Add("resource");
    public void OnActionExecuting(ActionExecutingContext context) => Stages.Add("action filter");
    public void OnActionExecuted(ActionExecutedContext context) => Stages.Add("action filter, after");
    public void OnResultExecuting(ResultExecutingContext context) => Stages.Add("result filter");
    public void OnResultExecuted(ResultExecutedContext context) => Stages.Add("result filter, after");
    public void OnResourceExecuted(ResourceExecutedContext context) => Stages.Add("resource, after");
}

public class LoggedBinder : Microsoft.AspNetCore.Mvc.ModelBinding.IModelBinder
{
    public Task BindModelAsync(Microsoft.AspNetCore.Mvc.ModelBinding.ModelBindingContext context)
    {
        StageFilter.Stages.Add("model binding");
        context.Result = Microsoft.AspNetCore.Mvc.ModelBinding.ModelBindingResult.Success("1");
        return Task.CompletedTask;
    }
}

[Route("filter-order")]
public class FilterOrderController : Controller
{
    [HttpGet]
    public IActionResult Get([ModelBinder(typeof(LoggedBinder))] string id)
    {
        StageFilter.Stages.Add("action method");
        return Ok(id);
    }
}

[ApiController, Authorize, Route("api-controller")]
public class OrdersApiController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new Order(1));
}

[Authorize, Route("mvc-action")]
public class OrdersMvcController : Controller
{
    [HttpGet]
    public IActionResult Index() => Content("ok");
}
