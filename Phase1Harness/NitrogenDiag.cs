using System.Globalization;
using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.Sandbox;

namespace Harness;

/// <summary>
/// تشخيص الأزوت: لماذا الغلة الفعلية منخفضة؟ يشغّل القمح القاسي بإدارة الاختبار القياسية
/// ثم بتغيير مدخل واحد في كل مرة (أزوت ابتدائي أعلى، تسميد أكبر، أزوت بلا إجهاد)،
/// ويطبع تفكيك الغلة = كتلة × HI × امتلاء، وجدولاً شهرياً للحالة الأساسية.
/// تُشغَّل: dotnet run -c Release -- n-diag
/// </summary>
public static class NitrogenDiag
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Run(string weatherCsv)
    {
        var weather = GoldenMaster.LoadWeather(weatherCsv);
        var crop = SampleData.BuildDurumWheatCropParameters();
        var (sow, baseEvents) = GoldenMaster.StandardManagement(crop, false);

        double fertTotal = baseEvents.Where(e => e.Type == ManagementEventType.Fertilization).Sum(e => e.AmountKgNHa);
        double initialN = GoldenMaster.StandardSoil().Layers.Sum(l => l.InitialNitrateKgHa);
        Console.WriteLine($"قمح قاسي | بذار {sow:yyyy-MM-dd} | تسميد قياسي {fertTotal:F0} كغ N/هـ | نترات ابتدائية {initialN:F0} كغ N/هـ");
        Console.WriteLine($"HI الكامن = {crop.HarvestIndexPotential:F2} | حساسية HI للإجهاد = {crop.HarvestIndexStressSensitivity:F2}");
        Console.WriteLine();
        Console.WriteLine("الحالة                                  | غلة   | كتلة   | HI فعلي | NDF وسطي | NDF إزهار-امتلاء | مجموع N مُطبَّق");

        (string name, double addNitrate, double fertFactor, bool autoN)[] cases =
        {
            ("أساسية (كما في الاختبار)",                 0,  1.0, false),
            ("نترات ابتدائية +30 لكل طبقة",              30, 1.0, false),
            ("تسميد ×2",                                 0,  2.0, false),
            ("نترات +30 وتسميد ×2",                      30, 2.0, false),
            ("أزوت تلقائي بلا إجهاد (الاحتياج الكلي)",   0,  1.0, true),
        };

        SimulationResult? baseline = null;
        foreach (var c in cases)
        {
            var soil = GoldenMaster.StandardSoil();
            foreach (var l in soil.Layers) l.InitialNitrateKgHa += c.addNitrate;
            var ev = baseEvents.Select(e => new ManagementEvent
            {
                Date = e.Date, Type = e.Type, AmountMm = e.AmountMm, AmountKgNHa = e.AmountKgNHa * c.fertFactor
            }).ToList();

            var r = new SimulationEngine().RunSimulation(crop.Clone(), soil, weather, ev, GoldenMaster.StandardSite(),
                sow, false, c.autoN, true);
            if (!r.Success) { Console.WriteLine($"{c.name} | فشل: {r.ErrorMessage}"); continue; }
            baseline ??= r;

            double hiEff = r.FinalBiomassKgHa > 0 ? r.FinalYieldKgHa / r.FinalBiomassKgHa : 0;
            double ndf = r.DailyStates.Average(d => d.NitrogenStressFactor);
            var repro = r.DailyStates.Where(d => d.Stage is GrowthStage.Flowering or GrowthStage.GrainFilling).ToList();
            double ndfRep = repro.Count > 0 ? repro.Average(d => d.NitrogenStressFactor) : double.NaN;
            double nApplied = fertTotal * c.fertFactor + c.addNitrate * soil.Layers.Count + r.TotalAutoAppliedNitrogenKgHa;

            Console.WriteLine($"{c.name,-40}| {r.FinalYieldKgHa,5:F0} | {r.FinalBiomassKgHa,6:F0} | {hiEff,7:F3} | {ndf,8:F2} | {ndfRep,16:F2} | {nApplied,8:F0}");
        }

        if (baseline != null)
        {
            Console.WriteLine();
            Console.WriteLine("الحالة الأساسية شهراً بشهر (آخر الشهر): شهر | نترات تربة | NDF وسطي | LAI | كتلة | تسميد الشهر");
            foreach (var g in baseline.DailyStates.GroupBy(d => (d.Date.Year, d.Date.Month)))
            {
                var last = g.Last();
                Console.WriteLine($"{g.Key.Year}-{g.Key.Month:00} | {last.SoilNitrateKgHa,6:F1} | {g.Average(d => d.NitrogenStressFactor),5:F2} | {last.LeafAreaIndex,4:F2} | {last.AbovegroundBiomassKgHa,6:F0} | {g.Sum(d => d.FertilizationAppliedKgNHa),4:F0}  [{last.Stage}]");
            }
        }
    }
}
