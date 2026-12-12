using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class PackTradeTiming
    {
        private struct Sample
        {
            internal int Frame, Calls, Repeats, Probes, SaleCalls, KeptProbes, SharedChecks;
            internal long Restore, Decide, Destroy, KeptDecide;
            internal long Total => Restore + Decide + Destroy + KeptDecide;

            internal void Append(StringBuilder report, string label)
            {
                double ms = 1000.0 / Stopwatch.Frequency;
                report.AppendLine($"{label} scope: saleCalls={SaleCalls}, otherCalls={Calls - SaleCalls}");
                report.AppendLine(FormattableString.Invariant(
                    $"{label}: frame={Frame}, calls={Calls}, samePackRepeats={Repeats}, probes={Probes}, restoreMs={Restore * ms:F3}, buyerMs={Decide * ms:F3}, destroyMs={Destroy * ms:F3}, keptProbes={KeptProbes}, keptBuyerMs={KeptDecide * ms:F3}, sharedChecks={SharedChecks}"));
            }
        }

        private static Sample current, worst;
        private struct ExposureSample
        {
            internal int Entries, DirectGroups, Probes, Confrontations;
            internal long Elapsed;

            internal void Append(StringBuilder report, string label) =>
                report.AppendLine(FormattableString.Invariant(
                    $"{label}: entries={Entries}, directGroups={DirectGroups}, probes={Probes}, confrontations={Confrontations}, elapsedMs={Elapsed * 1000.0 / Stopwatch.Frequency:F3}"));
        }

        private static ExposureSample latestExposure, peakExposure;
        private static int latestSaleDirectGroups, latestSaleProbes;
        private static long latestSaleElapsed;
        private static StoreClient buyer;
        private static readonly HashSet<int> packIds = new HashSet<int>();

        internal static void Begin(StoreClient client, GameItem pack, bool sale)
        {
            int frame = Time.frameCount;
            if (current.Frame != frame)
            {
                if (current.Total > worst.Total) worst = current;
                current = new Sample { Frame = frame };
                packIds.Clear();
            }
            if (buyer != client) packIds.Clear();
            buyer = client;
            current.Calls++;
            if (sale) current.SaleCalls++;
            if (!packIds.Add(pack.uniqueId)) current.Repeats++;
        }

        internal static void AddProbe(long start, long restored, long decided, long destroyed)
        {
            current.Probes++;
            current.Restore += restored - start;
            current.Decide += decided - restored;
            current.Destroy += destroyed - decided;
        }

        internal static void AddKeptProbe(long elapsed)
        {
            current.KeptProbes++;
            current.KeptDecide += elapsed;
        }

        internal static void AddSharedCheck() => current.SharedChecks++;

        internal static void RecordExposure(long elapsed, int entries, int directGroups, int probes, int confrontations)
        {
            latestExposure = new ExposureSample
            {
                Elapsed = elapsed, Entries = entries, DirectGroups = directGroups, Probes = probes,
                Confrontations = confrontations
            };
            if (elapsed >= peakExposure.Elapsed) peakExposure = latestExposure;
        }

        internal static void RecordSale(long elapsed, int directGroups, int probes)
        {
            latestSaleElapsed = elapsed;
            latestSaleDirectGroups = directGroups;
            latestSaleProbes = probes;
        }

        internal static void AppendReport(StringBuilder report)
        {
            if (current.Calls == 0)
                report.AppendLine("Sealed buyer checks: none observed");
            else
            {
                current.Append(report, "Latest sealed buyer checks");
                var peak = current.Total >= worst.Total ? current : worst;
                peak.Append(report, "Highest measured sealed buyer time");
            }
            if (peakExposure.Elapsed > 0)
            {
                latestExposure.Append(report, "Latest sealed exposure check");
                peakExposure.Append(report, "Highest measured sealed exposure time");
            }
            if (latestSaleElapsed > 0)
                report.AppendLine(FormattableString.Invariant(
                    $"Latest sealed sale checks: directGroups={latestSaleDirectGroups}, probes={latestSaleProbes}, elapsedMs={latestSaleElapsed * 1000.0 / Stopwatch.Frequency:F3}"));
        }

        internal static void Reset()
        {
            current = worst = default;
            latestExposure = peakExposure = default;
            latestSaleDirectGroups = latestSaleProbes = 0;
            latestSaleElapsed = 0;
            buyer = null;
            packIds.Clear();
        }
    }
}
