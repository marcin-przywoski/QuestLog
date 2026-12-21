using System;
using System.Collections.Generic;
using System.Text;
using BenchmarkDotNet.Attributes;
using QuestLog.GUI.Models;
using QuestLog.GUI.Services;

namespace QuestLog.Benchmarks
{
    [MemoryDiagnoser]
    public class EmailParsingBenchmarks
    {
        // Payloads replicate the real wire format produced by GetEmails.applescript:
        // - bodies are `plain text content` with newlines flattened to spaces and
        //   truncated at 500 chars + "..." by the script — larger bodies can never
        //   reach ParseEmails, so body size is not a benchmark parameter
        // - ids are numeric strings; subjects are single-line; sender name/address
        //   may be empty (the script's try blocks leave them blank on failure)
        // - dates are AppleScript's locale-dependent `time received as string` output
        // - "||" and "<<EMAIL>>" never appear inside fields (sanitizeForWire strips them)
        // - records are joined by "<<EMAIL>>" with no trailing separator

        [Params(50, 200)]
        public int EmailCount { get; set; }

        [Params("en-US", "pl-PL")]
        public string DateLocale { get; set; } = "en-US";

        private string _payload = string.Empty;

        [GlobalSetup]
        public void Setup()
        {
            _payload = BuildWirePayload(EmailCount, DateLocale);
        }

        [Benchmark]
        public int ParseEmails()
        {
            // ParseEmails eagerly materializes a List<Email>; returning a scalar
            // keeps BenchmarkDotNet from flagging a deferred IEnumerable.
            return ((List<Email>)AppleScriptOutlookService.ParseEmails(_payload)).Count;
        }

        private static readonly string[] Subjects =
        {
            "Re: Project status update",
            "FW: Invoice #2026/10/118",
            "Weekly sync — agenda",
            "Przypomnienie o spotkaniu",
            "Your order has been shipped",
            "Q4 budget review — action items",
            "Re: Re: Zapytanie ofertowe",
            "Deployment window this Friday",
            "Newsletter: .NET updates",
            "Uptime alert: resolved"
        };

        // "DisplayName|address" — the empty-name entry models the script's sender
        // lookup failing and leaving the field blank.
        private static readonly string[] Senders =
        {
            "Jan Kowalski|jan.kowalski@example.com",
            "Anna Nowak|anna.nowak@firma.pl",
            "John Smith|john.smith@example.com",
            "GitHub|notifications@github.com",
            "|unknown@example.com"
        };

        private static readonly string[] Words =
        {
            "the", "quick", "brown", "fox", "jumps", "over", "lazy", "dog",
            "zażółć", "gęślą", "jaźń", "meeting", "deadline", "review",
            "please", "find", "attached", "report", "regards", "team",
            "update", "issue", "fixed", "deployed", "production", "thanks"
        };

        private static readonly string[] EnDays =
            { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        private static readonly string[] EnMonths =
            { "January", "February", "March", "April", "May", "June", "July",
              "August", "September", "October", "November", "December" };

        private static readonly string[] PlDays =
            { "poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota", "niedziela" };

        private static readonly string[] PlMonths =
            { "stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca", "lipca",
              "sierpnia", "września", "października", "listopada", "grudnia" };

        private static string BuildWirePayload(int count, string dateLocale)
        {
            var random = new Random(42);
            var builder = new StringBuilder(count * 600);

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append("<<EMAIL>>");
                }

                string[] senderParts = Senders[random.Next(Senders.Length)].Split('|');
                builder.Append(100000 + random.Next(900000));
                builder.Append("||").Append(Subjects[random.Next(Subjects.Length)]);
                builder.Append("||").Append(senderParts[0]);
                builder.Append("||").Append(senderParts[1]);
                builder.Append("||").Append(BuildDate(random, dateLocale));
                builder.Append(random.Next(2) == 0 ? "||true" : "||false");
                builder.Append("||").Append(BuildBody(random));
            }

            return builder.ToString();
        }

        private static string BuildDate(Random random, string dateLocale)
        {
            int month = random.Next(12);
            int day = random.Next(1, 28);
            int hour = random.Next(24);
            int minute = random.Next(60);
            int second = random.Next(60);

            // TryParseExact validates weekday/date consistency, so the weekday must
            // match the actual date — random mismatched weekdays would unrealistically
            // push most records down the worst-case fallback chain.
            var date = new DateTime(2026, month + 1, day);
            int mondayFirstIndex = ((int)date.DayOfWeek + 6) % 7;

            if (dateLocale == "pl-PL")
            {
                // macOS pl-PL coercion: "poniedziałek, 12 października 2026 o 10:30:00"
                return $"{PlDays[mondayFirstIndex]}, {day} {PlMonths[month]} 2026 o {hour:D2}:{minute:D2}:{second:D2}";
            }

            // macOS en-US coercion: "Monday, October 12, 2026 at 10:30:00 AM"
            int hour12 = hour % 12 == 0 ? 12 : hour % 12;
            string amPm = hour < 12 ? "AM" : "PM";
            return $"{EnDays[mondayFirstIndex]}, {EnMonths[month]} {day}, 2026 at {hour12}:{minute:D2}:{second:D2} {amPm}";
        }

        private static string BuildBody(Random random)
        {
            // ~1 in 10 messages has no readable body (both content fallbacks
            // in the script fail, leaving the field empty).
            if (random.Next(10) == 0)
            {
                return string.Empty;
            }

            // ~1 in 5 non-empty bodies exceeds the script's 500-char cap and
            // arrives pre-truncated with a "..." suffix; most are short snippets.
            bool truncated = random.Next(5) == 0;
            int targetLength = truncated ? 500 : random.Next(80, 450);

            var body = new StringBuilder(targetLength + 24);
            while (body.Length < targetLength)
            {
                body.Append(Words[random.Next(Words.Length)]).Append(' ');
            }

            string result = body.ToString(0, Math.Min(targetLength, body.Length)).TrimEnd();

            if (truncated)
            {
                result += "...";
            }

            return result;
        }
    }
}
