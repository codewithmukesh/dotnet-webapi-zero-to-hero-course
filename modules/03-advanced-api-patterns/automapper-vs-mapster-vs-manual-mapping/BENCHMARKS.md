# Mapping Benchmarks

BenchmarkDotNet results for AutoMapper vs Mapster vs Mapperly vs FusionMapper vs Manual mapping on .NET 10.

## Setup

- **CPU**: Intel Core i9-9900KF 3.60GHz (Coffee Lake), 16 logical / 8 physical cores
- **OS**: Windows 11 (10.0.26300.10075)
- **SDK**: .NET 11.0.100 / Runtime: .NET 10.0.15, X64 RyuJIT x86-64-v3
- **BenchmarkDotNet**: 0.15.8
- **Packages**: AutoMapper 14.0.0, Mapster 10.0.12, Riok.Mapperly 4.3.1, FusionMapper 1.1.2

## Workload

One `Product -> ProductResponse` mapping per invocation. Each `Product` carries a nested `Category` and a `List<Tag>` of 3 items. AutoMapper, Mapster and Mapperly are pre-configured and pre-compiled at fixture construction; FusionMapper needs no configuration at all - its source generator emits the mapper at compile time and an interceptor rewrites the call site. The steady-state hot path is measured. Manual is the baseline.

## Results

| Method           | Mean     | Error    | StdDev   | Ratio | Gen0   | Allocated | Alloc Ratio |
|------------------|---------:|---------:|---------:|------:|-------:|----------:|------------:|
| Manual           | 54.03 ns | 1.313 ns | 3.870 ns |  1.01 | 0.0392 |     328 B |        1.00 |
| **Mapperly**     | **48.32 ns** | **1.623 ns** | **4.761 ns** | **0.90** | **0.0353** | **296 B** | **0.90** |
| **FusionMapper** | **48.94 ns** | **0.977 ns** | **2.019 ns** | **0.91** | **0.0353** | **296 B** | **0.90** |
| Mapster          | 123.47 ns | 2.472 ns | 4.938 ns |  2.30 | 0.0391 |     328 B |        1.00 |
| AutoMapper       | 120.47 ns | 2.413 ns | 5.828 ns |  2.24 | 0.0401 |     336 B |        1.02 |

## Headlines

- **Mapperly and FusionMapper are statistically tied for the fastest** (48.3 ns vs 48.9 ns, overlapping confidence intervals), both ~10% faster than Manual and allocating ~10% less memory per call (296 B vs 328 B). The 32 B saving comes from avoiding the closure that `List<T>.ConvertAll(static t => ...)` produces in the manual code path - both generators emit a pre-sized array filled by a direct loop instead.
- **FusionMapper matches Mapperly at zero configuration**: no profiles, no DI registration, no `CreateMap` - `source.Map().To<ProductResponse>()` is rewritten by a compile-time interceptor into a static generated mapper.
- **AutoMapper is ~2.2x slower than Manual** (120.5 ns vs 54.0 ns) and allocates only ~2% more memory. The "AutoMapper is 10x slower" narrative is true only for specific workloads (deep object graphs, missing configuration cache, cold-start); on the hot path with a pre-built mapper it is closer to ~2x.
- **Mapster lands at ~2.3x of Manual** (123.5 ns vs 54.0 ns) - on this machine slightly behind AutoMapper, and far from hand-written code.

## Reproduce

```bash
cd Mapping.Benchmarks
dotnet run -c Release
```
