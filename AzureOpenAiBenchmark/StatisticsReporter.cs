namespace AzureOpenAiBenchmark;

public static class StatisticsReporter
{
    public static void PrintConsole(IReadOnlyList<ModelStatistics> stats)
    {
        foreach (var group in stats.GroupBy(s => s.Scenario).OrderBy(g => g.Key))
        {
            Console.WriteLine();
            Console.WriteLine(new string('=', 120));
            Console.WriteLine($"Results — {group.Key} (times in ms)");
            Console.WriteLine(new string('=', 120));
            Console.WriteLine(
                $"{"Region",-6} {"Model",-21} {"Effort",-7} {"Metric",-8} {"Min",10} {"Avg",10} {"P50",10} {"P75",10} {"P95",10} {"Max",10}");
            Console.WriteLine(new string('-', 120));

            foreach (var s in group.OrderBy(s => s.Deployment).ThenBy(s => s.ReasoningEffort).ThenBy(s => s.Region))
            {
                PrintRow(s.Region, s.Deployment, s.ReasoningEffort, "TTFT", s.TtftMs, "F1");
                PrintRow(string.Empty, string.Empty, string.Empty, "Total", s.TotalMs, "F1");
                PrintRow(string.Empty, string.Empty, string.Empty, "Length", s.LengthChars, "F0", "   (chars)");
                var timeoutNote = s.TimedOutCount > 0 ? $", timeouts: {s.TimedOutCount} (>{BenchmarkConfig.CallTimeout.TotalSeconds:F0}s)" : string.Empty;
                var failedNote = s.FailedCount > 0 ? $", failed: {s.FailedCount}" : string.Empty;
                Console.WriteLine($"{string.Empty,-36} samples: {s.SampleCount}{timeoutNote}{failedNote}");
                Console.WriteLine(new string('-', 120));
            }
        }

        PrintRegionComparison(stats);
    }

    private static void PrintRegionComparison(IReadOnlyList<ModelStatistics> stats)
    {
        var regions = stats.Select(s => s.Region).Distinct().ToArray();
        if (regions.Length < 2)
        {
            return;
        }

        var baseline = regions[0];
        var otherRegions = regions.Skip(1).ToArray();
        var columns = regions.SelectMany(r => new[] { $"{r} TTFT", $"{r} Total" })
            .Concat(otherRegions.SelectMany(r => new[] { $"Δ{r} TTFT", $"Δ{r} Total" }))
            .ToArray();

        Console.WriteLine();
        Console.WriteLine($"Region comparison — P50 in ms, Δ = region minus {baseline}");
        Console.WriteLine(new string('=', 120));
        Console.WriteLine($"{"Scenario",-11} {"Model",-21} {"Effort",-7}" + string.Concat(columns.Select(c => $" {c,12}")));
        Console.WriteLine(new string('-', 120));

        foreach (var group in stats
                     .GroupBy(s => (s.Scenario, s.Deployment, s.ReasoningEffort))
                     .OrderBy(g => g.Key.Scenario).ThenBy(g => g.Key.Deployment).ThenBy(g => g.Key.ReasoningEffort))
        {
            var byRegion = group.ToDictionary(s => s.Region);
            var values = regions.SelectMany(r => new[] { byRegion[r].TtftMs.P50, byRegion[r].TotalMs.P50 })
                .Select(v => v.ToString("F1"))
                .Concat(otherRegions.SelectMany(r => new[]
                {
                    byRegion[r].TtftMs.P50 - byRegion[baseline].TtftMs.P50,
                    byRegion[r].TotalMs.P50 - byRegion[baseline].TotalMs.P50,
                }).Select(v => v.ToString("+0.0;-0.0")));

            Console.WriteLine(
                $"{group.Key.Scenario,-11} {group.Key.Deployment,-21} {group.Key.ReasoningEffort,-7}" +
                string.Concat(values.Select(v => $" {v,12}")));
        }
    }

    private static void PrintRow(string region, string model, string effort, string metric, MetricStats m, string format, string suffix = "")
    {
        Console.WriteLine(
            $"{region,-6} {model,-21} {effort,-7} {metric,-8} {m.Min.ToString(format),10} {m.Avg.ToString(format),10} " +
            $"{m.P50.ToString(format),10} {m.P75.ToString(format),10} " +
            $"{m.P95.ToString(format),10} {m.Max.ToString(format),10}{suffix}");
    }
}
