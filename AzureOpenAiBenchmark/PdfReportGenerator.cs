using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AzureOpenAiBenchmark;

public static class PdfReportGenerator
{
    private static readonly string PrimaryColor = Colors.Blue.Darken3;
    private static readonly string AccentColor = Colors.Blue.Lighten4;
    private static readonly string HeaderRowColor = Colors.Grey.Lighten3;
    private static readonly string BorderColor = Colors.Grey.Medium;

    public static string Save(
        IReadOnlyList<ModelStatistics> stats,
        TimeSpan wallClock,
        DateTimeOffset generatedAt,
        IReadOnlyList<FoundryRegion> regions,
        string outputDirectory)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        Directory.CreateDirectory(outputDirectory);
        var fileName = $"benchmark-{generatedAt.LocalDateTime:yyyyMMdd-HHmmss}.pdf";
        var path = Path.Combine(outputDirectory, fileName);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(10).FontFamily("Helvetica"));

                page.Header().Column(col =>
                {
                    col.Item().Text("Azure OpenAI Cross-Region Latency Benchmark")
                        .FontSize(20).Bold().FontColor(PrimaryColor);
                    col.Item().Text(
                            $"Generated {generatedAt.LocalDateTime:yyyy-MM-dd HH:mm:ss} " +
                            $"(UTC offset {generatedAt.Offset:hh\\:mm})")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingTop(6).LineHorizontal(2).LineColor(PrimaryColor);
                });

                page.Content().PaddingVertical(15).Column(col =>
                {
                    col.Spacing(20);
                    BuildSummary(col.Item(), stats, wallClock, regions);

                    foreach (var scenario in Enum.GetValues<BenchmarkScenario>())
                    {
                        var scenarioStats = stats.Where(s => s.Scenario == scenario)
                            .OrderBy(s => s.Deployment).ThenBy(s => s.ReasoningEffort).ThenBy(s => s.Region)
                            .ToArray();

                        if (scenarioStats.Length == 0)
                        {
                            continue;
                        }

                        BuildRegionComparisonSection(col.Item(), scenario, scenarioStats, regions);
                        BuildRankingSection(col.Item(), scenario, scenarioStats);
                        BuildDetailsSection(col.Item(), scenario, scenarioStats);
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf(path);

        return path;
    }

    private static void BuildSummary(
        IContainer container,
        IReadOnlyList<ModelStatistics> stats,
        TimeSpan wallClock,
        IReadOnlyList<FoundryRegion> regions)
    {
        container.Background(AccentColor).Padding(12).Column(col =>
        {
            col.Spacing(4);
            col.Item().Text("Configuration").FontSize(13).Bold().FontColor(PrimaryColor);
            foreach (var region in regions)
            {
                col.Item().Text($"Region {region.Name}: {region.ResourceName} ({region.Endpoint})");
            }
            col.Item().Text($"Test cells: {stats.Count} (regions x deployments x reasoning effort x scenario)");
            col.Item().Text(
                $"Single-turn volume: {BenchmarkConfig.SingleTurnIterations} iterations x " +
                $"{BenchmarkConfig.SingleTurnCallsPerIteration} parallel calls");
            col.Item().Text(
                $"Multi-turn volume: {BenchmarkConfig.MultiTurnIterations} iterations x " +
                $"{BenchmarkConfig.MultiTurnCallsPerIteration} parallel conversation(s) x " +
                $"{Prompts.MultiTurnUserMessages.Length} turns");
            col.Item().Text($"Warm-up calls per cell: {BenchmarkConfig.WarmupCallsPerModel}");
            col.Item().Text($"Per-call timeout: {BenchmarkConfig.CallTimeout.TotalSeconds:F0} s");
            col.Item().Text($"Total billed calls: {stats.Sum(s => s.SampleCount)}");
            col.Item().Text($"Timed-out calls: {stats.Sum(s => s.TimedOutCount)}");
            col.Item().Text($"Failed calls (rate-limited/transient errors): {stats.Sum(s => s.FailedCount)}");
            col.Item().Text($"Wall-clock duration: {wallClock.TotalSeconds:F1} s");
        });
    }

    private static void BuildRegionComparisonSection(
        IContainer container,
        BenchmarkScenario scenario,
        IReadOnlyList<ModelStatistics> stats,
        IReadOnlyList<FoundryRegion> regions)
    {
        if (regions.Count < 2)
        {
            return;
        }

        var baseline = regions[0].Name;
        var otherRegions = regions.Skip(1).Select(r => r.Name).ToArray();
        var columns = regions.SelectMany(r => new[] { $"{r.Name} TTFT", $"{r.Name} Total" })
            .Concat(otherRegions.SelectMany(r => new[] { $"Δ {r} TTFT", $"Δ {r} Total" }))
            .ToArray();

        container.Column(col =>
        {
            col.Spacing(8);
            col.Item().Text($"{scenario} — Region comparison (P50 ms, Δ vs {baseline})")
                .FontSize(13).Bold().FontColor(PrimaryColor);
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(3);
                    foreach (var _ in columns)
                    {
                        c.RelativeColumn(1.4f);
                    }
                });

                table.Header(header =>
                {
                    header.Cell().Background(HeaderRowColor).Padding(5).Text("Model / effort").Bold().FontSize(9);
                    foreach (var label in columns)
                    {
                        header.Cell().Background(HeaderRowColor).Padding(5).AlignRight().Text(label).Bold().FontSize(9);
                    }
                });

                foreach (var group in stats.GroupBy(s => (s.Deployment, s.ReasoningEffort)))
                {
                    var byRegion = group.ToDictionary(s => s.Region);
                    var values = regions.SelectMany(r => new[] { byRegion[r.Name].TtftMs.P50, byRegion[r.Name].TotalMs.P50 })
                        .Select(v => v.ToString("F1"))
                        .Concat(otherRegions.SelectMany(r => new[]
                        {
                            byRegion[r].TtftMs.P50 - byRegion[baseline].TtftMs.P50,
                            byRegion[r].TotalMs.P50 - byRegion[baseline].TotalMs.P50,
                        }).Select(v => v.ToString("+0.0;-0.0")));

                    table.Cell().BorderTop(1).BorderColor(BorderColor).Padding(4)
                        .Text($"{group.Key.Deployment} / {group.Key.ReasoningEffort}").FontSize(9).Bold();
                    foreach (var value in values)
                    {
                        table.Cell().BorderTop(1).BorderColor(BorderColor).Padding(4).AlignRight().Text(value).FontSize(9);
                    }
                }
            });
        });
    }

    private static void BuildRankingSection(IContainer container, BenchmarkScenario scenario, IReadOnlyList<ModelStatistics> stats)
    {
        container.Column(col =>
        {
            col.Spacing(8);
            col.Item().Text($"{scenario} — Ranking by P50").FontSize(13).Bold().FontColor(PrimaryColor);

            col.Item().Row(row =>
            {
                row.Spacing(10);
                row.RelativeItem().Element(c => RenderRanking(c, "TTFT P50 (ms, lower better)",
                    stats.OrderBy(s => s.TtftMs.P50).Select(s => (Label(s), s.TtftMs.P50)).ToArray(), "F1"));
                row.RelativeItem().Element(c => RenderRanking(c, "Total P50 (ms, lower better)",
                    stats.OrderBy(s => s.TotalMs.P50).Select(s => (Label(s), s.TotalMs.P50)).ToArray(), "F1"));
                row.RelativeItem().Element(c => RenderRanking(c, "Avg response (chars)",
                    stats.OrderByDescending(s => s.LengthChars.Avg).Select(s => (Label(s), s.LengthChars.Avg)).ToArray(), "F0"));
            });
        });
    }

    private static void RenderRanking(IContainer container, string title, (string Name, double Value)[] rows, string format)
    {
        container.Border(1).BorderColor(BorderColor).Padding(8).Column(col =>
        {
            col.Spacing(3);
            col.Item().Text(title).Bold().FontSize(10);
            col.Item().PaddingTop(4).Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(18);
                    c.RelativeColumn(3);
                    c.RelativeColumn(2);
                });
                for (var i = 0; i < rows.Length; i++)
                {
                    var (name, value) = rows[i];
                    table.Cell().Text($"{i + 1}.").FontSize(9);
                    table.Cell().Text(name).FontSize(9);
                    table.Cell().AlignRight().Text(value.ToString(format)).FontSize(9);
                }
            });
        });
    }

    private static void BuildDetailsSection(IContainer container, BenchmarkScenario scenario, IReadOnlyList<ModelStatistics> stats)
    {
        container.Column(col =>
        {
            col.Spacing(8);
            col.Item().Text($"{scenario} — Detailed statistics").FontSize(13).Bold().FontColor(PrimaryColor);
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(3);
                    c.RelativeColumn(2.2f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(1.4f);
                });

                table.Header(header =>
                {
                    foreach (var label in new[] { "Model / effort", "Metric" })
                    {
                        header.Cell().Background(HeaderRowColor).Padding(5)
                            .Text(label).Bold().FontSize(9);
                    }
                    foreach (var label in new[] { "Min", "Avg", "P50", "P75", "P95", "Max" })
                    {
                        header.Cell().Background(HeaderRowColor).Padding(5).AlignRight()
                            .Text(label).Bold().FontSize(9);
                    }
                });

                foreach (var s in stats)
                {
                    var notes = new List<string>();
                    if (s.TimedOutCount > 0)
                    {
                        notes.Add($"{s.TimedOutCount} timeout{(s.TimedOutCount == 1 ? string.Empty : "s")}");
                    }
                    if (s.FailedCount > 0)
                    {
                        notes.Add($"{s.FailedCount} failed");
                    }
                    var modelLabel = notes.Count > 0 ? $"{Label(s)}\n({string.Join(", ", notes)})" : Label(s);
                    AppendMetricRow(table, modelLabel, "TTFT (ms)", s.TtftMs, "F1", topBorder: true);
                    AppendMetricRow(table, string.Empty, "Total (ms)", s.TotalMs, "F1");
                    AppendMetricRow(table, string.Empty, "Length (chars)", s.LengthChars, "F0");
                }
            });
        });
    }

    private static string Label(ModelStatistics s) => $"{s.Region} / {s.Deployment} / {s.ReasoningEffort}";

    private static void AppendMetricRow(
        TableDescriptor table,
        string model,
        string metric,
        MetricStats m,
        string format,
        bool topBorder = false)
    {
        var border = topBorder ? 1f : 0f;

        table.Cell().BorderTop(border).BorderColor(BorderColor).Padding(4)
            .Text(model).FontSize(9).Bold();
        table.Cell().BorderTop(border).BorderColor(BorderColor).Padding(4)
            .Text(metric).FontSize(9);

        foreach (var value in new[] { m.Min, m.Avg, m.P50, m.P75, m.P95, m.Max })
        {
            table.Cell().BorderTop(border).BorderColor(BorderColor).Padding(4).AlignRight()
                .Text(value.ToString(format)).FontSize(9);
        }
    }
}
