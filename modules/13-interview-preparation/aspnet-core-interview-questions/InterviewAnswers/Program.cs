using InterviewAnswers;

var tests = new Dictionary<string, Func<Task>>
{
    ["scopes"] = DependencyInjectionTests.ScopeValidationAsync,
    ["dbcontext"] = DependencyInjectionTests.CaptiveDbContextAsync,
    ["disposal"] = DependencyInjectionTests.DisposalAsync,
    ["cors"] = PipelineTests.CorsOrderAsync,
    ["filters"] = PipelineTests.FilterOrderAsync,
    ["httpcontext"] = PipelineTests.LateHttpContextReadsAsync,
    ["cookie"] = PipelineTests.CookieLoginAsync,
    ["worker"] = WorkerTests.RunAsync,
    ["httpclient"] = HttpClientTests.RunAsync,
};

var selected = args.Length == 0 ? tests.Keys.ToArray() : args;
var unknown = selected.Where(name => !tests.ContainsKey(name)).ToArray();
if (unknown.Length > 0)
{
    Console.WriteLine($"Unknown test: {string.Join(", ", unknown)}. Choose from: {string.Join(", ", tests.Keys)}");
    return 1;
}

Console.WriteLine($".NET {Environment.Version}");
foreach (var name in selected)
{
    Console.WriteLine($"\n== {name}");
    await tests[name]();
}

return 0;
