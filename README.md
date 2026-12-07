# CerbiStream Benchmark Suite

Compares **CerbiStream**, **Serilog**, **NLog**, **log4net**, and **Microsoft.Extensions.Logging** with **real providers and real sinks**.

Earlier published “parity / zero overhead” numbers from this repository were **invalid**: `BuildLogger` cleared every configured provider and installed a disabled no-op logger, so no library formatted or wrote anything. That path is gone.

## Methodology

Every benchmark exercises a real logging pipeline:

| Sink | What is measured |
|------|------------------|
| **Console** | Library formats and writes to console; `Console.Out` is redirected to `TextWriter.Null` so terminal I/O does not dominate. |
| **File** | Library writes under the OS temp path (`cerbi-bench-files`). |
| **Async** | Each library’s own async wrapper where one exists (Serilog `WriteTo.Async`, NLog `AsyncTargetWrapper`, log4net `BufferingForwardingAppender`, CerbiStream `WithAsyncConsoleOutput`). MEL has no first-party async console sink. |

Comparable scenarios use the same structured template:

```text
Order {OrderId} processed in {Ms} ms
```

CerbiStream-specific scenarios:

- **Plain** — `EnableDevModeMinimal()` (richer console path; larger allocations)
- **Lean** — `EnableMinimalMode()` + console on + queue disabled
- **Production-shaped** — `EnableProductionMode()` + console on + queue disabled + governance checks off (governance is scenario 3)
- **Governance** — `AddCerbiGovernanceRuntime` over Serilog file and MEL console, with **no-violation** and **PII-redacted** payloads

Framework: BenchmarkDotNet 0.15.8, Release, Server GC (project setting), warmup 3 / iterations 10, `MemoryDiagnoser`.

Sanity check (not for timing): `dotnet run ... -- verify` confirms console/file sinks emit.

## Package versions

Pinned in `Cerbi-Benchmark-Tests/Cerbi-Benchmark-Tests.csproj` (exact versions, no floating ranges):

| Package | Version |
|---------|---------|
| CerbiStream | **2.0.127** (latest published on NuGet as of this run) |
| Cerbi.Governance.Runtime | 2.0.43 |
| Cerbi.Governance.Core | 2.2.37 |
| Serilog / Console / File / Async / MEL ext | 4.3.0 / 6.1.1 / 7.0.0 / 2.1.0 / 9.0.2 |
| NLog / NLog.Extensions.Logging | 6.0.7 / 6.1.0 |
| log4net | 3.2.0 |
| Microsoft.Extensions.Logging.* | 9.0.10 |
| BenchmarkDotNet | 0.15.8 |

CerbiStream’s latest published line is still **2.0.x**; master work toward **2.1.0** is not on NuGet yet. Use a local project reference for that (below).

### Point at a local CerbiStream build

Pass the MSBuild property **before** `--` (BDN args go after):

```bash
dotnet run --project Cerbi-Benchmark-Tests/Cerbi-Benchmark-Tests.csproj -c Release \
  -p:CerbiStreamProjectPath=/absolute/path/to/CerbiStream.csproj
```

Or when restoring/building:

```bash
dotnet build Cerbi-Benchmark-Tests.sln -c Release \
  -p:CerbiStreamProjectPath=/absolute/path/to/CerbiStream.csproj
```

To pin a different NuGet version without a local project:

```bash
dotnet build -p:CerbiStreamPackageVersion=2.0.127
```

## How to run

Requirements: .NET SDK 9.x.

```bash
# Full suite (default when no BDN args are passed)
dotnet run --project Cerbi-Benchmark-Tests/Cerbi-Benchmark-Tests.csproj -c Release

# Filtered run + exporters
dotnet run --project Cerbi-Benchmark-Tests/Cerbi-Benchmark-Tests.csproj -c Release -- \
  --filter '*' --artifacts ./Cerbi-Benchmark-Tests/results --exporters json github csv html

# Sanity-check that sinks actually emit (not for timing)
dotnet run --project Cerbi-Benchmark-Tests/Cerbi-Benchmark-Tests.csproj -c Release -- verify
```

PR CI runs a **Dry** smoke on `S1_MEL_Console` only. Smoke output is not a performance claim.

## Hardware for the results below

See [`Cerbi-Benchmark-Tests/results/RUN_INFO.md`](Cerbi-Benchmark-Tests/results/RUN_INFO.md):

- Shared KVM cloud VM, Intel Xeon (guest) **2.40 GHz**, **4 vCPU**, ~16 GiB RAM
- Ubuntu 24.04.5 LTS, kernel 6.12.x
- .NET SDK **9.0.321** / runtime 9.0.23
- Other agent processes may share the VM — treat numbers as **indicative**, not lab-grade

Re-run on dedicated hardware before publishing marketing figures.

## Current results (2026-12-07)

Full artifacts: [`Cerbi-Benchmark-Tests/results/`](Cerbi-Benchmark-Tests/results/)  
Table source: [`CerbiBenchmark.RealSinkBenchmarks-report-github.md`](Cerbi-Benchmark-Tests/results/CerbiBenchmark.RealSinkBenchmarks-report-github.md)

### Console (null writer)

| Method | Mean | Allocated |
|--------|-----:|----------:|
| NLog async console | 305 ns | 416 B |
| NLog console | 413 ns | 419 B |
| log4net console | 601 ns | 597 B |
| MEL console (baseline) | 617 ns | 312 B |
| Serilog console | 657 ns | 1432 B |
| Serilog async console | 1,029 ns | 1432 B |
| CerbiStream plain (`EnableDevModeMinimal`) | 1,412 ns | 1704 B |
| CerbiStream async console | 1,390 ns | 1704 B |
| CerbiStream lean (`EnableMinimalMode`) | 176 ns | 304 B |
| CerbiStream production-shaped | 171 ns | 304 B |
| log4net “async” (`BufferingForwardingAppender`) | 19,483 ns | 17.5 KB |

Plain CerbiStream is **slower and heavier** than MEL/Serilog/NLog/log4net console in this configuration — not parity. Lean/production presets take a **different, thinner** CerbiStream path (verify still emits lines); do not treat them as the same work as `EnableDevModeMinimal`.

### File

| Method | Mean | Allocated |
|--------|-----:|----------:|
| NLog async file | 298 ns | 418 B |
| Serilog async file | 599 ns | 649 B |
| NLog file | 975 ns | 419 B |
| Serilog file | 1,185 ns | 5088 B |
| log4net file | 1,638 ns | 440 B |
| CerbiStream file fallback | 3,779 ns | 1232 B |
| log4net buffering “async” file | 19,595 ns | 17.4 KB |

Async file means often return sooner while work continues on a background queue — not full durability latency.

### Governance (`Cerbi.Governance.Runtime` over Serilog / MEL)

| Method | Mean | Allocated |
|--------|-----:|----------:|
| MEL console, no governance | 674 ns | 312 B |
| Serilog file, no governance | 1,173 ns | — |
| Cerbi gov → MEL console, no violation | 7,285 ns | 3218 B |
| Cerbi gov → MEL console, PII redacted | 8,203 ns | 5896 B |
| Cerbi gov → Serilog file, no violation | 7,750 ns | 5096 B |
| Cerbi gov → Serilog file, PII redacted | 9,398 ns | 7544 B |

Governance adds **roughly an order of magnitude** over the inner logger alone in this run. That cost is real; weigh it against compliance value. It is **not** zero.

### What we are **not** claiming

- No “all loggers ~60 ns parity” claim (that came from the no-op provider bug).
- No “zero overhead” or “zero runtime cost” for governance.
- No claim that CerbiStream plain logging matches or beats Serilog/NLog/log4net/MEL.
- Charts under `Cerbi-Benchmark-Tests/Charts/` are **historical / obsolete** and reflect the invalid suite.

## Caveats

1. **Async sinks** measure enqueue/return latency, not full durability of the background write.
2. **Console + null writer** still runs formatting and sink code; it is not a pure in-memory no-op.
3. **CerbiStream production-shaped** disables the queue and turns governance checks off so scenario 1 measures the logging path; queue shipping and `AddCerbiGovernanceRuntime` are measured separately.
4. **log4net** goes through a thin MEL adapter that formats the template then calls `ILog.Info(string)`. Its `BufferingForwardingAppender` path allocates heavily here and is a weak “async sink” stand-in.
5. Numbers move with CPU load, disk, and package versions. Always cite the pinned versions and hardware with any published table.

## Project layout

```text
Cerbi-Benchmark-Tests/
  RealSinkBenchmarks.cs   # the suite
  Program.cs              # full run / BDN filter / verify
  governance.json         # Cerbi governance profile used by runtime scenarios
  results/                # checked-in full-run reports
```
