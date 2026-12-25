# ASP.NET Core interview questions: the tests

These are the main tests behind [ASP.NET Core Interview Questions and Answers](https://codewithmukesh.com/blog/aspnet-core-interview-questions/). Each one starts a small app on a free local port and prints what happened.

```bash
cd InterviewAnswers
dotnet run -c Release -f net10.0          # all tests
dotnet run -c Release -f net11.0 -- cookie # one test
```

You need the .NET 11 SDK to build, and the runtime of each version that you want to run (.NET 8, 10 or 11).

| Test | Question | What it shows |
|---|---|---|
| `scopes` | Q14 | `Build()` reports a captive dependency only in Development |
| `dbcontext` | Q14 | 100 parallel requests with a `DbContext` in a singleton, then with a scoped one |
| `cors` | Q6 | The 401 loses its CORS header when CORS runs last |
| `disposal` | Q16 | Disposable transients from the root container stay in memory |
| `filters` | Q22 | The order of the MVC filters |
| `httpcontext` | Q27 | Late reads of `HttpContext` on a busy server |
| `cookie` | Q30 | 401 or 302 for each kind of endpoint |
| `worker` | Q31, Q32 | A worker that throws, that blocks the start, and that survives a timeout |
| `httpclient` | Q33 | Connections opened by 1,000 calls |

The numbers of `dbcontext` and `httpcontext` depend on timing, so they change a little on every run and every machine.
