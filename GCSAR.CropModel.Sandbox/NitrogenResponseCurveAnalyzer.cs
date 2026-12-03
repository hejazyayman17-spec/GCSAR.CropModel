using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;

namespace GCSAR.CropModel.Sandbox;

/// <summary>
/// يُشغّل المحرك الحقيقي (لا تقريبًا) عبر عدة مستويات إجمالية من الأزوت، بنفس
/// نسب التوزيع الحقيقية من الأطروحة (20%/40%/20%/20% عند نفس المواعيد الفينولوجية
/// التقريبية)، ويُبقي بقية الإدارة (الري) كما هي. الهدف: منحنى استجابة موثوق
/// مبني على الكود المُصرَّف فعليًا، لا تقريب بايثون خارجي.
/// </summary>
public static class NitrogenResponseCurveAnalyzer
{
    public record NLevelResult(double TotalNKgHa, double BiomassKgHa, double YieldKgHa, double Nue);

    private static readonly (int DayOffset, double Fraction)[] SplitFractions =
    {
        (20, 0.20), // بعد الإنبات (ظهور ورقة 4-6)
        (47, 0.40), // بدء الإزهار
        (60, 0.20), // الطور اللبني
        (75, 0.20)  // تطور الجنين
    };

    public static List<NLevelResult> Explore(
        CropParameters baselineCrop,
        SoilProfile soil,
        IReadOnlyList<WeatherRecord> weather,
        IReadOnlyList<ManagementEvent> baseManagement,
        SiteLocation site,
        DateTime sowingDate,
        IReadOnlyList<double> nLevelsKgHa)
    {
        var engine = new SimulationEngine();
        var results = new List<NLevelResult>();

        // نحتفظ بكل الأحداث غير التسميدية كما هي (الري والبذار)، ونستبدل فقط أحداث التسميد
        var nonFertilizationEvents = baseManagement
            .Where(m => m.Type != ManagementEventType.Fertilization)
            .ToList();

        foreach (var totalN in nLevelsKgHa)
        {
            var management = new List<ManagementEvent>(nonFertilizationEvents);
            foreach (var (dayOffset, fraction) in SplitFractions)
            {
                management.Add(new ManagementEvent
                {
                    Date = sowingDate.AddDays(dayOffset),
                    Type = ManagementEventType.Fertilization,
                    AmountKgNHa = totalN * fraction
                });
            }

            var crop = baselineCrop.Clone();
            var result = engine.RunSimulation(crop, soil, weather, management, site, sowingDate);

            double biomass = result.Success ? result.FinalBiomassKgHa : 0.0;
            double yieldKgHa = result.Success ? result.FinalYieldKgHa : 0.0;
            double nue = totalN > 0 ? yieldKgHa / totalN : 0.0;

            results.Add(new NLevelResult(totalN, biomass, yieldKgHa, nue));
        }

        return results;
    }
}
