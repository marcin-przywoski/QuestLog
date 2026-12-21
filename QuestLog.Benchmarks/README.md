# QuestLog.Benchmarks

BenchmarkDotNet harness for measuring allocation/memory behavior of QuestLog's hot paths — currently the AppleScript wire-format parser (`AppleScriptOutlookService.ParseEmails`) and its per-record `ParseDate` fallback chain.

The project is part of `QuestLog.slnx`; the installer is protected by `CD.yml` publishing only `QuestLog.GUI/QuestLog.GUI.csproj` (a bare solution publish would pack the benchmark exe into the Velopack installer).

## Run

```bash
# All benchmarks, Release build (required — Debug is rejected by BenchmarkDotNet)
dotnet run --project QuestLog.Benchmarks -c Release

# Filter to one class / one method
dotnet run --project QuestLog.Benchmarks -c Release -- --filter '*EmailParsing*'
dotnet run --project QuestLog.Benchmarks -c Release -- --filter '*EnUS*'

# Fast smoke run (single short iteration, results are not statistically valid)
dotnet run --project QuestLog.Benchmarks -c Release -- --job Dry
```

Every benchmark class uses `[MemoryDiagnoser]`, so the report includes `Allocated` bytes and `Gen0/1/2` collections per operation in addition to timings. Full reports land in `QuestLog.Benchmarks/BenchmarkDotNet.Artifacts/` (gitignored).

## Coverage notes

- `ParseEmails` is parameterized over email count (`50` = the production fetch size in `MainWindowViewModel`, `200` = large-inbox stress) and date locale (`en-US`/`pl-PL` — the two shapes osascript emits). Payloads replicate the real wire format from `GetEmails.applescript`: plain-text bodies newline-flattened and pre-truncated at 500 chars + `"..."`, numeric ids, occasionally empty senders/bodies, no separator characters inside fields. Body size is not a parameter — the script caps it, so larger bodies can never reach the parser. The dominant allocations are `string.Split` arrays, per-field `Trim`, and the `Email` objects themselves.
- `ParseDate` covers both real osascript date shapes plus the worst case: an unparseable string walks all cultures × explicit formats before returning `DateTime.MinValue`. Measured reality on net6.0: the pl-PL shape always parses via exact format 2 regardless of host culture, while the en-US shape currently **never parses** — production format 1 uses Java-style specifiers (`EEEE`, `a`) that .NET treats as literals, and `TryParse` rejects the `at` filler word in every culture — so `ParseDate_AppleScriptEnUS` measures the same full-chain cost as the worst case until the parser is fixed.
- `IEmailService`'s osascript calls are macOS-only and not benchmarkable cross-platform; parsing is the platform-neutral memory-relevant surface.
