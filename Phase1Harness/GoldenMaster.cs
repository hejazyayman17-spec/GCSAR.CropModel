using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;

namespace Harness;

/// <summary>
/// بوابة القبول: بصمة دقيقة (بتّية) لمخرجات المحرك على كل أصناف الكود وثلاث حالات تشغيل.
/// تُشغَّل قبل الهيكلة وبعدها، ويجب أن تتطابق البصمتان حرفياً.
/// </summary>
public static class GoldenMaster
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static List<WeatherRecord> LoadWeather(string path)
    {
        var list = new List<WeatherRecord>();
        foreach (var line in File.ReadAllLines(path).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var p = line.Split(',');
            list.Add(new WeatherRecord
            {
                Date = DateTime.ParseExact(p[0], "M/d/yyyy", Inv),
                MaxTempC = double.Parse(p[1], Inv),
                MinTempC = double.Parse(p[2], Inv),
                SolarRadiationMJ = double.Parse(p[3], Inv),
                PrecipitationMm = double.Parse(p[4], Inv),
                VaporPressureDeficitKPa = double.Parse(p[5], Inv),
                WindSpeedMs = double.Parse(p[6], Inv),
                ReferenceET0Mm = 0
            });
        }
        return list;
    }

    public static SoilProfile StandardSoil() => new()
    {
        Name = "تربة قياسية (طبقتان)",
        Layers = new List<SoilLayer>
        {
            new() { ThicknessCm = 30, FieldCapacity = 0.32, WiltingPoint = 0.15, BulkDensityGCm3 = 1.30, InitialWaterContent = 0.28, InitialNitrateKgHa = 15 },
            new() { ThicknessCm = 40, FieldCapacity = 0.30, WiltingPoint = 0.14, BulkDensityGCm3 = 1.33, InitialWaterContent = 0.25, InitialNitrateKgHa = 8 },
        }
    };

    public static SiteLocation StandardSite() => new() { Name = "السفيرة", LatitudeDegrees = 36.07, ElevationM = 348 };

    static bool IsWinterCrop(CropParameters c) => c.CropName.Contains("قمح") || c.CropName.Contains("شعير");

    public static (DateTime sowing, List<ManagementEvent> events) StandardManagement(CropParameters c, bool withHarvest)
    {
        var ev = new List<ManagementEvent>();
        DateTime sow;
        if (IsWinterCrop(c))
        {
            sow = new DateTime(2024, 12, 1);
            for (int d = 100; d <= 180; d += 14) ev.Add(new() { Date = sow.AddDays(d), Type = ManagementEventType.Irrigation, AmountMm = 40 });
            ev.Add(new() { Date = sow.AddDays(30), Type = ManagementEventType.Fertilization, AmountKgNHa = 60 });
            ev.Add(new() { Date = sow.AddDays(100), Type = ManagementEventType.Fertilization, AmountKgNHa = 40 });
            if (withHarvest) ev.Add(new() { Date = sow.AddDays(190), Type = ManagementEventType.Harvest });
        }
        else
        {
            sow = new DateTime(2024, 7, 1);
            for (int d = 7; d <= 100; d += 7) ev.Add(new() { Date = sow.AddDays(d), Type = ManagementEventType.Irrigation, AmountMm = 45 });
            ev.Add(new() { Date = sow.AddDays(21), Type = ManagementEventType.Fertilization, AmountKgNHa = 60 });
            if (withHarvest) ev.Add(new() { Date = sow.AddDays(120), Type = ManagementEventType.Harvest });
        }
        return (sow, ev);
    }

    static string Canon(object? v) => v switch
    {
        null => "null",
        double d => BitConverter.DoubleToInt64Bits(d).ToString("x16", Inv),
        float f => BitConverter.SingleToInt32Bits(f).ToString("x8", Inv),
        DateTime t => t.Ticks.ToString(Inv),
        Enum e => e.ToString(),
        bool b => b ? "1" : "0",
        _ => Convert.ToString(v, Inv) ?? ""
    };

    public static string Fingerprint(SimulationResult r)
    {
        var sb = new StringBuilder();
        sb.Append(Canon(r.FinalYieldKgHa)).Append('|').Append(Canon(r.FinalBiomassKgHa)).Append('|')
          .Append(Canon(r.TotalAutoAppliedNitrogenKgHa)).Append('|').Append(Canon(r.TotalActualEvapotranspirationMm)).Append('|')
          .Append(Canon(r.TotalTranspirationPathBiomassKgHa)).Append('|').Append(r.Success ? "1" : "0").Append('\n');
        var props = typeof(DailyState).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType.IsPrimitive || p.PropertyType.IsEnum || p.PropertyType == typeof(DateTime) || p.PropertyType == typeof(string))
            .OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
        foreach (var d in r.DailyStates)
        {
            foreach (var p in props) sb.Append(Canon(p.GetValue(d))).Append(',');
            sb.Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    public static IEnumerable<(string name, CropParameters crop)> AllCodeCultivars()
    {
        var t = typeof(GCSAR.CropModel.Sandbox.SampleData);
        foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name.StartsWith("Build") && m.GetParameters().Length == 0 && m.ReturnType == typeof(CropParameters)).OrderBy(m => m.Name, StringComparer.Ordinal))
            yield return (m.Name, (CropParameters)m.Invoke(null, null)!);
    }

    /// <summary>runner: يتلقى (اسم، معاملات) ويُرجع معاملات تُمرَّر للمحرك (قبل الهيكلة: نفسها؛ بعدها: المركَّبة)</summary>
    public static List<string> Run(string weatherCsv, Func<string, CropParameters, (CropParameters crop, Action<SoilProfile>? soilFix)> prepare)
    {
        var weather = LoadWeather(weatherCsv);
        var lines = new List<string>();
        foreach (var (name, original) in AllCodeCultivars())
        {
            foreach (var mode in new[] { "real", "optimal", "autoWater", "realWithHarvest" })
            {
                var (crop, soilFix) = prepare(name, original);
                var (sow, ev) = StandardManagement(crop, mode == "realWithHarvest");
                bool autoW = mode is "optimal" or "autoWater";
                bool autoN = mode == "optimal";
                var evUsed = mode == "optimal" ? new List<ManagementEvent>() : ev;
                var engine = new SimulationEngine();
                var soil = StandardSoil(); soilFix?.Invoke(soil);
                var res = engine.RunSimulation(crop, soil, weather, evUsed, StandardSite(), sow, autoW, autoN, true);
                var stages = res.DailyStates.GroupBy(d => d.Stage).Select(g => g.Key + "@" + g.Min(x => x.Date).ToString("yyyyMMdd")).ToList();
                lines.Add(string.Join("|", name, mode, res.Success ? "ok" : "FAIL",
                    res.FinalYieldKgHa.ToString("R", Inv), res.FinalBiomassKgHa.ToString("R", Inv), res.DailyStates.Count,
                    string.Join(",", stages), Fingerprint(res)));
            }
        }
        return lines;
    }
}
