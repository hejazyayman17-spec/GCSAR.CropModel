using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// تتبّع الأطوار الفينولوجية عبر درجة اليوم الحرارية التراكمية (GDD).
///
/// ✅ السقف الحراري الأعلى (UpperTemperatureCapC):
/// Ohio State AGF-0101 (Abendroth et al. 2011) وRitchie-Otter (1985):
/// Tmax_فعّال = min(Tmax, UpperTemperatureCapC) — فوق ٣٠°م للذرة، كفاءة
/// التمثيل الضوئي وتراكم الكتلة الحيوية تتراجع، فلا يُحسَب GDD إضافي.
/// هذا قيد بيئي حقيقي يُؤثّر على طول الموسم الفعلي لا الغلة مباشرة
/// (الضرر المباشر يُعالَج منفصلاً بـKsThermal عبر MaxTempThresholdC).
/// </summary>
public class PhenologyModule : IPhenologyModule
{
    public PhenologyOutput Advance(
        double previousCumulativeGDD,
        double maxTempC,
        double minTempC,
        double baseTempC,
        IReadOnlyDictionary<GrowthStage, double> thermalRequirements,
        double upperTempCapC = 30.0,
        double vernalizationFactor = 1.0)
    {
        // تطبيق السقف الحراري الأعلى (Ohio State AGF-0101)
        double effectiveTmax = Math.Min(maxTempC, upperTempCapC);
        double effectiveTmin = Math.Max(minTempC, baseTempC);
        double rawGdd = Math.Max(0.0, (effectiveTmax + effectiveTmin) / 2.0 - baseTempC);

        // ✅ تأثير Vernalization: GDD الفعّال = rawGDD × vernFactor
        // قبل اكتمال التبريد (vernFactor<1): الفينولوجيا تتأخر
        // بعد اكتماله (vernFactor=1): يتراكم GDD بشكل طبيعي
        // للذرة: vernFactor=1 دائماً → لا تأثير
        double dailyGdd = rawGdd * vernalizationFactor;
        double cumulative = previousCumulativeGDD + dailyGdd;

        var stage = thermalRequirements
            .Where(kv => kv.Value <= cumulative)
            .OrderByDescending(kv => kv.Value)
            .Select(kv => (GrowthStage?)kv.Key)
            .FirstOrDefault() ?? GrowthStage.Sowing;

        return new PhenologyOutput(stage, cumulative);
    }
}
