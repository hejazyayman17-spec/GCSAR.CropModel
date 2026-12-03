using System.Reflection;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
namespace Harness;
public static class Diag
{
    public static void Run(string weatherCsv)
    {
        var all = GoldenMaster.AllCodeCultivars().ToDictionary(x => x.name, x => x.crop);
        var a = all["BuildMediumMaizeCropParameters"]; var b = all["BuildEarlyMaizeCropParameters"];
        Console.WriteLine("=== فروق المعاملات: المتوسطة ← المبكرة ===");
        foreach (var p in typeof(CropParameters).GetProperties().Where(p => p.PropertyType == typeof(double)))
        {
            var va = (double)p.GetValue(a)!; var vb = (double)p.GetValue(b)!;
            if (va != vb) Console.WriteLine($"{p.Name,-40} {va,10:0.####} → {vb,10:0.####}");
        }
        foreach (var kv in a.ThermalRequirements) { var vb = b.ThermalRequirements[kv.Key]; if (kv.Value != vb) Console.WriteLine($"GDD_{kv.Key,-36} {kv.Value,10:0.####} → {vb,10:0.####}"); }
        var w = GoldenMaster.LoadWeather(weatherCsv);
        foreach (var (name, c) in new[] { ("المتوسطة", a), ("المبكرة", b) })
        {
            var (sow, _) = GoldenMaster.StandardManagement(c, false);
            var r = new SimulationEngine().RunSimulation(c, GoldenMaster.StandardSoil(), w, new List<ManagementEvent>(), GoldenMaster.StandardSite(), sow, true, true, true);
            var d = r.DailyStates;
            Console.WriteLine($"\n--- {name} (الأمثل) أيام={d.Count} غلة={r.FinalYieldKgHa:0} كتلة={r.FinalBiomassKgHa:0}");
            foreach (var p in typeof(DailyState).GetProperties().Where(p => p.PropertyType == typeof(double) && (p.Name.Contains("Stress") || p.Name.Contains("LeafArea") || p.Name.Contains("Biomass") || p.Name.Contains("Gdd") || p.Name.Contains("GDD"))))
            {
                var vals = d.Select(x => (double)p.GetValue(x)!).ToList();
                Console.WriteLine($"{p.Name,-34} متوسط={vals.Average():0.###} آخر={vals.Last():0.###} أقصى={vals.Max():0.###}");
            }
            Console.WriteLine("الأطوار: " + string.Join(", ", d.GroupBy(x => x.Stage).Select(g => g.Key + "@" + g.Min(x => x.Date).ToString("MM-dd"))));
        }
    }
}
public static class Diag2
{
    static void One(string label, List<WeatherRecord> w, string baseName, Action<CropParameters> mod)
    {
        var c = GoldenMaster.AllCodeCultivars().First(x => x.name == baseName).crop;
        mod(c);
        var (sow, _) = GoldenMaster.StandardManagement(c, false);
        var r = new SimulationEngine().RunSimulation(c, GoldenMaster.StandardSoil(), w, new List<ManagementEvent>(), GoldenMaster.StandardSite(), sow, true, true, true);
        var d = r.DailyStates;
        Console.WriteLine($"{label,-44} دورة={d.Count,3}ي  LAI={d.Max(x => x.LeafAreaIndex):0.0}  حرارة={d.Average(x => x.ThermalStressFactor):0.00}  كتلة={r.FinalBiomassKgHa/1000:0.0}t  غلة={r.FinalYieldKgHa/1000:0.0}t");
    }
    static void Scale(CropParameters c, double f)
    {
        foreach (var k in c.ThermalRequirements.Keys.ToList()) if (c.ThermalRequirements[k] > 0) c.ThermalRequirements[k] *= f;
    }
    public static void Run(string weatherCsv)
    {
        var w = GoldenMaster.LoadWeather(weatherCsv);
        const string M = "BuildMediumMaizeCropParameters";
        var med = GoldenMaster.AllCodeCultivars().First(x => x.name == M).crop;
        Console.WriteLine($"الافتراضي: WUE*={med.NormalizedTranspirationEfficiency} RUE={med.RadiationUseEfficiency} MaxLAI={med.MaxLeafAreaIndex} HI={med.HarvestIndexPotential} k={med.ExtinctionCoefficient}");
        Console.WriteLine("حساسية غلة الأمثل (بذار 1 يوليو، عتبات نضج عند 1815):");
        void S(string name, Action<CropParameters> m) => One(name, w, M, c => { Scale(c, 1815.0 / 2227.0); m(c); });
        S("الأساس", c => { });
        foreach (var v in new[] { 6.0, 10.0 }) S($"WUE*={v}", c => c.NormalizedTranspirationEfficiency = v);
        foreach (var v in new[] { 2.5, 3.8 }) S($"RUE={v}", c => c.RadiationUseEfficiency = v);
        foreach (var v in new[] { 4.0, 6.0 }) S($"MaxLAI={v}", c => c.MaxLeafAreaIndex = v);
        foreach (var v in new[] { 0.45, 0.55 }) S($"HI={v}", c => c.HarvestIndexPotential = v);
        foreach (var f in new[] { 0.7, 1.3 }) S($"عتبات النضج ×{f} ({1815*f:0})", c => Scale(c, f));
    }
}
public static class Diag3
{
    static string One(List<WeatherRecord> w, string baseName, Action<CropParameters> mod)
    {
        var c = GoldenMaster.AllCodeCultivars().First(x => x.name == baseName).crop; mod(c);
        var (sow, _) = GoldenMaster.StandardManagement(c, false);
        var r = new SimulationEngine().RunSimulation(c, GoldenMaster.StandardSoil(), w, new List<ManagementEvent>(), GoldenMaster.StandardSite(), sow, true, true, true);
        return $"دورة={r.DailyStates.Count,3} كتلة={r.FinalBiomassKgHa / 1000:0.0}t غلة={r.FinalYieldKgHa / 1000:0.00}t";
    }
    static void Scale(CropParameters c, double f) { foreach (var k in c.ThermalRequirements.Keys.ToList()) if (c.ThermalRequirements[k] > 0) c.ThermalRequirements[k] *= f; }
    public static void Run(string weatherCsv)
    {
        var w = GoldenMaster.LoadWeather(weatherCsv);
        const string W = "BuildSham7WheatCropParameters";
        var b = GoldenMaster.AllCodeCultivars().First(x => x.name == W).crop;
        Console.WriteLine($"قمح سلمية (أمثل، بذار 1 ديسمبر، طقس السفيرة): RUE={b.RadiationUseEfficiency} MaxLAI={b.MaxLeafAreaIndex} HI={b.HarvestIndexPotential} WUE*={b.NormalizedTranspirationEfficiency} ارتباع={b.VernalizationHoursRequired}");
        Console.WriteLine("الأساس".PadRight(26) + One(w, W, c => { }));
        foreach (var f in new[] { 0.85, 1.15 }) Console.WriteLine($"عتبات الأطوار ×{f}".PadRight(26) + One(w, W, c => Scale(c, f)));
        foreach (var v in new[] { 1.3, 2.0 }) Console.WriteLine($"RUE={v}".PadRight(26) + One(w, W, c => c.RadiationUseEfficiency = v));
        foreach (var v in new[] { 4.0, 6.0 }) Console.WriteLine($"MaxLAI={v}".PadRight(26) + One(w, W, c => c.MaxLeafAreaIndex = v));
        foreach (var v in new[] { 0.40, 0.50 }) Console.WriteLine($"HI={v}".PadRight(26) + One(w, W, c => c.HarvestIndexPotential = v));
        foreach (var v in new[] { 4.5, 6.5 }) Console.WriteLine($"WUE*={v}".PadRight(26) + One(w, W, c => c.NormalizedTranspirationEfficiency = v));
        foreach (var v in new[] { 300.0, 900.0 }) Console.WriteLine($"ساعات الارتباع={v}".PadRight(26) + One(w, W, c => c.VernalizationHoursRequired = v));
    }
}
