using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// يجمع مسارَي إنتاج الكتلة الحيوية الكامنة (بير-لامبرت + مونتيث للإشعاع،
/// وTanner-Sinclair المنسوب إلى VPD للنتح)، ثم يطبّق العامل الأكثر تقييدًا
/// بين إجهاد الماء والأزوت (مبدأ Liebig) على الأصغر بينهما.
///
/// ✅ إصلاح #1 (المراجعة العلمية): إجهاد N مزدوج على مسار النتح
/// المسار القائم على النتح يستخدم actualTranspirationMm الذي يحمل بالفعل
/// أثر إجهاد الماء (actT = potT × SWDF). لذا minLimitingStress على هذا المسار
/// يجب أن يحتوي N والحرارة فقط (لا الماء مرة ثانية).
/// المسار القائم على الإشعاع لا يحمل إجهاد الماء مسبقاً → يُضرب بالإجهاد الكامل.
/// </summary>
public class GrowthModule : IGrowthModule
{
    private const double ParFraction = 0.5;
    private const double GramsPerM2ToKgPerHa = 10.0;

    public GrowthOutput ComputeDailyGrowth(
        double leafAreaIndex,
        double extinctionCoefficient,
        double radiationUseEfficiency,
        double incidentSolarRadiationMJ,
        double actualTranspirationMm,
        double normalizedTranspirationEfficiency,
        double vaporPressureDeficitKPa,
        double minLimitingStressFactor,
        double nitrogenAndThermalStressFactor = 1.0)
    {
        double fIPAR = 1.0 - Math.Exp(-extinctionCoefficient * leafAreaIndex);
        double interceptedParMJ = fIPAR * incidentSolarRadiationMJ * ParFraction;

        // المسار القائم على الإشعاع — لا يحمل إجهاد الماء مسبقاً
        // يُضرب بـminLimitingStress الكامل (ماء + N + حرارة)
        double deltaBiomassRadiation = radiationUseEfficiency * interceptedParMJ * GramsPerM2ToKgPerHa;
        double radiationPathActual = deltaBiomassRadiation * Math.Clamp(minLimitingStressFactor, 0.0, 1.0);

        // المسار القائم على النتح (Tanner-Sinclair):
        // actualTranspirationMm = potentialT × SWDF → يحمل إجهاد الماء بالفعل
        // ✅ لا نُضيف WaterStressFactor مرة ثانية — فقط N والحرارة
        double deltaBiomassTranspiration = vaporPressureDeficitKPa > 0.01
            ? actualTranspirationMm * normalizedTranspirationEfficiency / vaporPressureDeficitKPa * GramsPerM2ToKgPerHa
            : double.PositiveInfinity;
        double transpirationPathActual = double.IsPositiveInfinity(deltaBiomassTranspiration)
            ? radiationPathActual
            : deltaBiomassTranspiration * Math.Clamp(nitrogenAndThermalStressFactor, 0.0, 1.0);

        // مبدأ Liebig: العامل الأكثر تقييداً
        double actualDailyIncrement = Math.Min(radiationPathActual, transpirationPathActual);

        double transpirationPathBiomass = double.IsPositiveInfinity(deltaBiomassTranspiration)
            ? 0.0 : deltaBiomassTranspiration;

        return new GrowthOutput(Math.Max(0.0, actualDailyIncrement), fIPAR, transpirationPathBiomass);
    }
}
