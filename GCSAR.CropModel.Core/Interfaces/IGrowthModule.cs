namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>
/// TranspirationPathBiomassKgHa: الزيادة الخام من مسار النتح وحده (ΔBt، قبل
/// min() مع مسار الإشعاع وقبل أي إجهاد) - تُراكَم منفصلة لغرض تقرير "الكثافة
/// الحيوية المرجعية" (WP*/AquaCrop، FAO-66، Steduto et al. 2012) - يمثّل السقف
/// النظري المستقل عن الإجهاد لكفاءة تحويل النتح إلى كتلة حيوية (WUE*).
/// </summary>
public record GrowthOutput(double DailyBiomassIncrementKgHa, double InterceptedParFraction, double TranspirationPathBiomassKgHa);

/// <summary>
/// وحدة فرعية قابلة للاستبدال - تجمع مسارَي النتح والإشعاع (ΔBp = min(ΔBt, ΔBr))
/// ثم تطبق معامل الإجهاد المُركَّب الذي يحسبه المستدعي (SimulationEngine) -
/// حاليًا دمج ضربي لثلاثة أبعاد: SWDF × NDF × Ks_الحراري
/// (ΔBa = ΔBp × minLimitingStressFactor، حيث الاسم تاريخي، لم يعد min() فعليًا)
/// </summary>
public interface IGrowthModule
{
    GrowthOutput ComputeDailyGrowth(
        double leafAreaIndex,
        double extinctionCoefficient,
        double radiationUseEfficiency,
        double incidentSolarRadiationMJ,
        double actualTranspirationMm,
        double normalizedTranspirationEfficiency,
        double vaporPressureDeficitKPa,
        double minLimitingStressFactor,
        double nitrogenAndThermalStressFactor = 1.0);
}
