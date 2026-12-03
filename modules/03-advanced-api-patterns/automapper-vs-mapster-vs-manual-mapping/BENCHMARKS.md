# Mapping Benchmarks

BenchmarkDotNet results for AutoMapper vs Mapster vs Mapperly vs FusionMapper vs Manual mapping on .NET 10.

## Setup

- **CPU**: Intel Core i9-9900KF 3.60GHz (Coffee Lake), 16 logical / 8 physical cores
- **OS**: Windows 11 (10.0.26300.10075)
- **SDK**: .NET 11.0.100 / Runtime: .NET 10.0.15, X64 RyuJIT x86-64-v3
- **BenchmarkDotNet**: 0.15.8
- **Packages**: AutoMapper 14.0.0, Mapster 10.0.12, Riok.Mapperly 4.3.1, FusionMapper 1.1.1

## Workload

One `Product -> ProductResponse` mapping per invocation. Each `Product` carries a nested `Category` and a `List<Tag>` of 3 items. AutoMapper, Mapster and Mapperly are pre-configured and pre-compiled at fixture construction; FusionMapper needs no configuration at all - its source generator emits the mapper at compile time and an interceptor rewrites the call site. The steady-state hot path is measured. Manual is the baseline.

## Results

| Method       | Mean     | Error    | StdDev   | Ratio | Gen0   | Allocated | Alloc Ratio |
|--------------|---------:|---------:|---------:|------:|-------:|----------:|------------:|
| Manual       | 52.94 ns | 1.907 ns | 5.473 ns |  1.01 | 0.0392 |     328 B |        1.00 |
| **Mapperly** | **49.90 ns** | **1.044 ns** | **2.600 ns** | **0.95** | **0.0353** | **296 B** |    **0.90** |
| FusionMapper | 57.46 ns | 1.199 ns | 3.342 ns |  1.10 | 0.0353 |     296 B |        0.90 |
| Mapster      | 118.96 ns | 1.864 ns | 1.455 ns |  2.27 | 0.0391 |     328 B |        1.00 |
| AutoMapper   | 113.57 ns | 2.257 ns | 3.089 ns |  2.17 | 0.0401 |     336 B |        1.02 |

## Headlines

- **Mapperly is the fastest on this workload** (~6% faster than Manual, 49.9 ns vs 52.9 ns) and allocates ~10% less memory per call (296 B vs 328 B). The 32 B saving comes from avoiding the closure that `List<T>.ConvertAll(static t => ...)` produces in the manual code path - Mapperly's generated code emits a direct `for` loop instead.
- **FusionMapper is a close second at zero configuration** (57.5 ns, ratio 1.10) with the same 296 B allocation profile as Mapperly. No profiles, no DI registration, no `CreateMap` - `source.Map().To<ProductResponse>()` is rewritten by a compile-time interceptor into a static generated mapper.
- **AutoMapper is ~2.2x slower than Manual** (113.6 ns vs 52.9 ns) and allocates only ~2% more memory. The "AutoMapper is 10x slower" narrative is true only for specific workloads (deep object graphs, missing configuration cache, cold-start); on the hot path with a pre-built mapper it is closer to ~2x.
- **Mapster lands at ~2.3x of Manual** (119.0 ns vs 52.9 ns) - on this machine slightly behind AutoMapper, and far from hand-written code.

## Reproduce

```bash
cd Mapping.Benchmarks
dotnet run -c Release
```
