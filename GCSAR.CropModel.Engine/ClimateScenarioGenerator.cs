using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine;

/// <summary>
/// يُطبِّق إزاحة حرارة وتأثير CO2 على طقس ومعاملات محصول حقيقيين، لبناء سيناريو
/// مناخي - راجع CLIMATE_CHANGE_ROADMAP.md للتصميم الكامل والمراجع العلمية.
///
/// الحرارة: تُضاف مباشرة لـTmax/Tmin - كل الآليات اللاحقة (GDD، الإجهاد الحراري،
/// ET0) تعمل بلا أي تعديل إضافي، لأنها تقرأ الحرارة الجديدة تلقائيًا.
/// عجز ضغط بخار الماء (VPD) يُعاد حسابه تناسبيًا مع ضغط التشبّع الجديد (بافتراض
/// ثبات الرطوبة النسبية تحت الاحترار - تبسيط قياسي في أدبيات تغيّر المناخ).
///
/// CO2: يُطبَّق على RUE وWUE* فقط (لا معاملات أخرى)، بتدريج خطي بين نقطتَي
/// ارتساء حقيقيتين من تجارب FACE (Steduto/FAO-66؛ Cao et al. 2022؛ مراجعة
/// Long lab 2020) - مُتمايز بين C3 (القمح: يستفيد عبر القناتين) وC4 (الذرة: عبر
/// WUE* فقط، لا تحفّز مباشر لـRUE موثَّق تجريبيًا).
/// </summary>
public static class ClimateScenarioGenerator
{
    public static List<WeatherRecord> ApplyTemperatureShift(IReadOnlyList<WeatherRecord> baseline, double deltaTempC)
    {
        return baseline.Select(w =>
        {
            double meanOld = (w.MaxTempC + w.MinTempC) / 2.0;
            double meanNew = meanOld + deltaTempC;
            double esOld = SaturationVaporPressure(meanOld);
            double esNew = SaturationVaporPressure(meanNew);
            double vpdScale = esOld > 1e-6 ? esNew / esOld : 1.0;

            return new WeatherRecord
            {
                Date = w.Date,
                MaxTempC = w.MaxTempC + deltaTempC,
                MinTempC = w.MinTempC + deltaTempC,
                SolarRadiationMJ = w.SolarRadiationMJ,
                PrecipitationMm = w.PrecipitationMm,
                VaporPressureDeficitKPa = w.VaporPressureDeficitKPa * vpdScale,
                WindSpeedMs = w.WindSpeedMs,
                ReferenceET0Mm = 0 // إجباري إعادة حساب بالحرارة الجديدة، لا استخدام القيمة القديمة المُخزَّنة
            };
        }).ToList();
    }

    private static double SaturationVaporPressure(double tempC) =>
        0.6108 * Math.Exp(17.27 * tempC / (tempC + 237.3));

    /// <summary>
    /// نسخة معدَّلة من معاملات المحصول تعكس تأثير CO2 على RUE وWUE* - لا تُعدِّل
    /// الأصل، ولا تلمس أي معامل آخر (الحرارة الكاردينالية، منحنى الأزوت... تبقى كما هي).
    /// </summary>
    public static CropParameters ApplyCo2Effect(CropParameters baseCrop, CropFamily family, double co2IncreasePercent)
    {
        var adjusted = baseCrop.Clone();

        double rueMultiplier, wueMultiplier;
        if (family == CropFamily.Wheat)
        {
            // نقطة ارتساء RUE: +50% CO2 (200ppm عن قاعدة 400) → +18% (متوسط FACE، 186 دراسة C3)
            rueMultiplier = 1.0 + (co2IncreasePercent / 50.0) * 0.18;
            // نقطة ارتساء WUE*: +100% CO2 (مضاعفة) → +49.9% (Cao et al. 2022، قمح)
            wueMultiplier = 1.0 + (co2IncreasePercent / 100.0) * 0.499;
        }
        else
        {
            // الذرة C4: لا تحفّز مباشر لـRUE موثَّق تجريبيًا (FACE) - يبقى ثابتًا
            rueMultiplier = 1.0;
            // نقطة ارتساء WUE*: +100% CO2 → +27.8% (Cao et al. 2022، ذرة)
            wueMultiplier = 1.0 + (co2IncreasePercent / 100.0) * 0.278;
        }

        adjusted.RadiationUseEfficiency *= rueMultiplier;
        adjusted.NormalizedTranspirationEfficiency *= wueMultiplier;
        return adjusted;
    }
}
