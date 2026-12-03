using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.Engine.Calibration;

namespace Harness;

public static class CalibratorTests
{
    static int pass, fail;
    static void Check(string name, bool ok, string? detail = null)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}{(ok || detail == null ? "" : "  -> " + detail)}");
    }
    static readonly GrowthStage[] Order = { GrowthStage.Emergence, GrowthStage.Vegetative, GrowthStage.Flowering, GrowthStage.GrainFilling, GrowthStage.Maturity };

    static SimulationResult Run(CropParameters c, List<WeatherRecord> w, DateTime sow)
        => new SimulationEngine().RunSimulation(c, GoldenMaster.StandardSoil(), w, new List<ManagementEvent>(), GoldenMaster.StandardSite(), sow, true, true, true);

    static Dictionary<GrowthStage, DateTime> FirstDates(SimulationResult r)
        => Order.Where(s => r.DailyStates.Any(d => d.Stage == s)).ToDictionary(s => s, s => r.DailyStates.First(d => d.Stage == s).Date.Date);

    public static int Run(string weatherCsv)
    {
        var w = GoldenMaster.LoadWeather(weatherCsv);

        // ذهاب وإياب: مشاهدات "مُولَّدة" من المحرك نفسه ← اشتقاق ← إعادة تشغيل ⇒ التواريخ نفسها
        foreach (var name in new[] { "BuildMediumMaizeCropParameters", "BuildSham7WheatCropParameters", "BuildBreadWheatCropParameters", "BuildBarleyCropParameters" })
        {
            var crop = GoldenMaster.AllCodeCultivars().First(x => x.name == name).crop;
            var (sow, _) = GoldenMaster.StandardManagement(crop, false);
            var obs = FirstDates(Run(crop, w, sow));
            var der = PhenologyCalibrator.Derive(w, sow, obs, crop);
            Check($"اشتقاق بلا أخطاء: {name} ({obs.Count} أطوار)", !der.HasErrors);
            bool bounded = obs.Keys.All(s => der.Thresholds[s] >= crop.ThermalRequirements[s] - 1e-9 && der.Thresholds[s] < crop.ThermalRequirements[s] + 30);
            Check($"العتبة المشتقة ضمن يوم حراري واحد من الأصلية: {name}", bounded,
                string.Join(", ", obs.Keys.Select(s => $"{s}:{crop.ThermalRequirements[s]:0.#}→{der.Thresholds[s]:0.#}")));
            var c2 = crop.Clone(); der.ApplyTo(c2);
            var back = FirstDates(Run(c2, w, sow));
            Check($"إعادة التشغيل بالعتبات المشتقة تُنتج التواريخ نفسها: {name}",
                obs.Keys.All(s => back.TryGetValue(s, out var d) && d == obs[s]),
                string.Join(", ", obs.Keys.Where(s => !back.TryGetValue(s, out var d) || d != obs[s]).Select(s => s.ToString())));
        }

        // تواريخك الحالية (ذرة، بذار 1 يوليو، Tbase=10): تحقق مستقل من حسابي بـPython: 16/354/709/1060/1373
        {
            var crop = GoldenMaster.AllCodeCultivars().First(x => x.name == "BuildMediumMaizeCropParameters").crop;
            var sow = new DateTime(2024, 7, 1);
            var obs = new Dictionary<GrowthStage, DateTime>
            {
                [GrowthStage.Emergence] = new(2024, 7, 1), [GrowthStage.Vegetative] = new(2024, 7, 21),
                [GrowthStage.Flowering] = new(2024, 8, 11), [GrowthStage.GrainFilling] = new(2024, 9, 1), [GrowthStage.Maturity] = new(2024, 9, 21)
            };
            var der = PhenologyCalibrator.Derive(w, sow, obs, crop, new PlausibilityBounds(85, 150));
            var expect = new Dictionary<GrowthStage, int> { [GrowthStage.Emergence] = 16, [GrowthStage.Vegetative] = 354, [GrowthStage.Flowering] = 709, [GrowthStage.GrainFilling] = 1060, [GrowthStage.Maturity] = 1373 };
            Check("تواريخك: العتبات المشتقة تطابق الحساب المستقل", expect.All(kv => (int)Math.Round(der.Thresholds[kv.Key]) == kv.Value),
                string.Join(", ", der.Thresholds.Select(kv => $"{kv.Key}={kv.Value:0.0}")));
            Console.WriteLine("      " + string.Join(" | ", Order.Select(s => $"{s}: {der.Thresholds[s]:0.0}")));
            Check("تواريخك: تحذير الإنبات يوم البذار", der.Findings.Any(f => f.Code == "EMERGENCE_ON_SOWING_DAY"));
            Check("تواريخك: تحذير طول الدورة (82 يوماً)", der.Findings.Any(f => f.Code == "CYCLE_OUT_OF_RANGE"));
            var c2 = crop.Clone(); der.ApplyTo(c2);
            var back = FirstDates(Run(c2, w, sow));
            Check("تواريخك: المحرك بالعتبات المشتقة يعيد تواريخك المُشاهَدة", obs.All(kv => back[kv.Key] == kv.Value),
                string.Join(", ", obs.Where(kv => back[kv.Key] != kv.Value).Select(kv => $"{kv.Key}: {back[kv.Key]:MM-dd} بدل {kv.Value:MM-dd}")));
        }

        // فحوص الجودة
        {
            var crop = GoldenMaster.AllCodeCultivars().First(x => x.name == "BuildMediumMaizeCropParameters").crop;
            var sow = new DateTime(2024, 7, 1);
            bool Has(Dictionary<GrowthStage, DateTime> o, string code) => PhenologyCalibrator.Derive(w, sow, o, crop).Findings.Any(f => f.Code == code);
            Check("خطأ: تاريخ قبل البذار", Has(new() { [GrowthStage.Emergence] = new(2024, 6, 20) }, "BEFORE_SOWING"));
            Check("خطأ: ترتيب غير زمني", Has(new() { [GrowthStage.Flowering] = new(2024, 8, 1), [GrowthStage.Vegetative] = new(2024, 8, 10) }, "ORDER"));
            Check("خطأ: تاريخ خارج الطقس", Has(new() { [GrowthStage.Maturity] = new(2026, 1, 1) }, "OUTSIDE_WEATHER"));
            Check("تحذير: طوران في يوم واحد", Has(new() { [GrowthStage.Flowering] = new(2024, 8, 1), [GrowthStage.GrainFilling] = new(2024, 8, 1) }, "SAME_DAY"));
            Check("خطأ: لا مشاهدات", PhenologyCalibrator.Derive(w, sow, new Dictionary<GrowthStage, DateTime>(), crop).HasErrors);
            bool threw = false; try { PhenologyCalibrator.Derive(w, sow, new Dictionary<GrowthStage, DateTime> { [GrowthStage.Emergence] = new(2024, 6, 20) }, crop).ApplyTo(crop.Clone()); } catch (InvalidOperationException) { threw = true; }
            Check("لا يُطبَّق اشتقاق فيه أخطاء", threw);
        }
        Console.WriteLine($"\nالنتيجة: {pass} نجح، {fail} فشل");
        return fail == 0 ? 0 : 2;
    }

    public static void Derive(string weatherCsv, string sowing, string cropName, IEnumerable<string> pairs)
    {
        var w = GoldenMaster.LoadWeather(weatherCsv);
        var crop = GoldenMaster.AllCodeCultivars().First(x => x.name == cropName).crop;
        var obs = new Dictionary<GrowthStage, DateTime>();
        foreach (var p in pairs) { var kv = p.Split('='); obs[Enum.Parse<GrowthStage>(kv[0], true)] = DateTime.Parse(kv[1]); }
        var der = PhenologyCalibrator.Derive(w, DateTime.Parse(sowing), obs, crop);
        Console.WriteLine($"الطور            التاريخ      يوم من البذار   العتبة المشتقة");
        foreach (var s in Order.Where(obs.ContainsKey).Where(der.Thresholds.ContainsKey))
            Console.WriteLine($"{s,-15} {obs[s]:yyyy-MM-dd}   {der.DaysFromSowing[s],8}   {der.Thresholds[s],14:0.0}");
        foreach (var f in der.Findings) Console.WriteLine($"[{f.Severity}] {f.Code}: {f.Message}");
    }
}
