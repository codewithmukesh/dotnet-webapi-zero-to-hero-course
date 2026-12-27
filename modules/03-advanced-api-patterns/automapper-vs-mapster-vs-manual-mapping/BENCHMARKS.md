# Mapping Benchmarks

BenchmarkDotNet results for AutoMapper vs Mapster vs Mapperly vs FusionMapper vs Manual mapping on .NET 10.

## Setup

- **CPU**: Intel Core i9-9900KF 3.60GHz (Coffee Lake), 16 logical / 8 physical cores
- **OS**: Windows 11 (10.0.26300.10251)
- **SDK**: .NET 11.0.100 / Runtime: .NET 10.0.16, X64 RyuJIT x86-64-v3
- **BenchmarkDotNet**: 0.15.8
- **Packages**: AutoMapper 14.0.0, Mapster 10.0.12, Riok.Mapperly 4.3.1, FusionMapper 1.2.0

## Workload

One `Product -> ProductResponse` mapping per invocation. Each `Product` carries a nested `Category` and a `List<Tag>` of 3 items. AutoMapper, Mapster and Mapperly are pre-configured and pre-compiled at fixture construction; FusionMapper needs no configuration at all - its source generator emits the mapper at compile time and an interceptor rewrites the call site. The steady-state hot path is measured. Manual is the baseline.

## Results

| Method           | Mean     | Error    | StdDev   | Ratio | Gen0   | Allocated | Alloc Ratio |
|------------------|---------:|---------:|---------:|------:|-------:|----------:|------------:|
| Manual           | 52.35 ns | 1.215 ns | 3.505 ns |  1.00 | 0.0392 |     328 B |        1.00 |
| Mapperly         | 47.68 ns | 0.811 ns | 0.678 ns |  0.91 | 0.0353 |     296 B |        0.90 |
| **FusionMapper** | **45.06 ns** | **0.946 ns** | **1.051 ns** | **0.86** | **0.0353** | **296 B** | **0.90** |
| Mapster          | 116.15 ns | 1.240 ns | 1.036 ns |  2.23 | 0.0391 |     328 B |        1.00 |
| AutoMapper       | 111.51 ns | 0.498 ns | 0.416 ns |  2.14 | 0.0401 |     336 B |        1.02 |

## Headlines

- **FusionMapper is the fastest on this workload** (45.1 ns, ratio 0.86) - ~14% faster than Manual and ~6% faster than Mapperly, with the same 296 B allocation profile as Mapperly (~10% less than Manual). The 32 B saving comes from avoiding the closure that `List<T>.ConvertAll(static t => ...)` produces in the manual code path - both generators emit a pre-sized array filled by a direct loop instead.
- **FusionMapper wins at zero configuration**: no profiles, no DI registration, no `CreateMap` - `source.Map().To<ProductResponse>()` is rewritten by a compile-time interceptor into a static generated mapper with a specialized collection loop.
- **Mapperly is a close second** (47.7 ns, ratio 0.91) with the same 296 B allocations - the two source generators are in a league of their own versus the runtime mappers.
- **AutoMapper is ~2.1x slower than Manual** (111.5 ns vs 52.4 ns) and allocates only ~2% more memory. The "AutoMapper is 10x slower" narrative is true only for specific workloads (deep object graphs, missing configuration cache, cold-start); on the hot path with a pre-built mapper it is closer to ~2x.
- **Mapster lands at ~2.2x of Manual** (116.2 ns vs 52.4 ns) - on this machine slightly behind AutoMapper, and far from hand-written code.

## Reproduce

```bash
cd Mapping.Benchmarks
dotnet run -c Release
```
