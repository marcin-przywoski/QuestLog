using System;
using BenchmarkDotNet.Attributes;
using QuestLog.GUI.Services;

namespace QuestLog.Benchmarks
{
    [MemoryDiagnoser]
    public class DateParsingBenchmarks
    {
        // Inputs are the real shapes osascript emits for `time received as string`:
        // AppleScript coerces dates using the macOS system locale. Which fallback
        // path they hit depends on the benchmark host's CurrentCulture — the same
        // culture-dependence production has.

        // en-US macOS coercion — hot path on an en-US machine.
        [Benchmark]
        public DateTime ParseDate_AppleScriptEnUS()
        {
            return AppleScriptOutlookService.ParseDate("Monday, October 12, 2026 at 10:30:00 AM");
        }

        // pl-PL macOS coercion — hot path on a pl-PL machine, fallback chain elsewhere.
        [Benchmark]
        public DateTime ParseDate_AppleScriptPlPL()
        {
            return AppleScriptOutlookService.ParseDate("poniedziałek, 12 października 2026 o 10:30:00");
        }

        // Unparseable input: exercises the full fallback chain (2 cultures ×
        // TryParse + 6 formats × 2 cultures × TryParseExact) — the worst-case
        // bound. Not a baseline: ratios against a pathological input read backwards.
        [Benchmark]
        public DateTime ParseDate_Unparseable()
        {
            return AppleScriptOutlookService.ParseDate("not a date at all");
        }
    }
}
