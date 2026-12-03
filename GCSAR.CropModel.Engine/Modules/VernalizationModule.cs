using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// نموذج التبريد الشتوي (Vernalization) للقمح والشعير.
/// المراجع: Chouard (1960)؛ Ritchie-Otter (1985)؛ Porter-Gawith (1999)؛
/// توزيع الحرارة داخل اليوم: نموذج جيبي قياسي، مشابه لأسلوب Parton-Logan (1981)
/// المستخدَم شيوعاً في نمذجة المحاصيل لتوليد سلسلة حرارة ساعية من Tmin/Tmax اليوميين.
///
/// المبدأ الفيزيولوجي: النباتات الشتوية تحتاج تعرّضاً لفترة برد كافية
/// (ساعات تحت درجة حرارة معينة) قبل أن تستطيع الانتقال للإزهار.
/// بدون اكتمال التبريد → النبات يبقى في الطور الخضري ولا يُزهر.
///
/// ⚠️ إصلاح جذري 2026 (راجع نقاش المحادثة): النسخة السابقة كانت تحسب "هل متوسط
/// اليوم (Tmean) يقع ضمن المدى؟" فقط — تبسيط يُقلِّل التأهيل بشكل ممنهج في مناخ
/// قاري كحلب/السفيرة، حيث يوم بفارق حراري كبير (مثلاً Tmin=0°م، Tmax=16°م،
/// Tmean=8°م) كان يُحتسَب صفر ساعة بالكامل رغم أن ساعات الليل الباردة فعلياً
/// كانت كافية فيزيولوجياً. الإصلاح: إعادة بناء توزيع حراري تقريبي لـ24 ساعة من
/// Tmin/Tmax نفسيهما (بلا حاجة لحساب شروق/غروب فلكي إضافي)، وتطبيق دالة الكفاءة
/// على كل ساعة على حدة بدل المتوسط الخام - يلتقط ساعات الليل/الفجر الباردة التي
/// كانت تُفقَد بالكامل سابقاً.
/// </summary>
public static class VernalizationModule
{
    /// <summary>
    /// ساعة الذروة الحرارية اليومية التقريبية (منتصف بعد الظهر، نمط قياسي شائع
    /// في نماذج التوزيع الحراري اليومي من Tmin/Tmax، مستقل عن خط العرض تبسيطاً).
    /// </summary>
    private const double PeakHour = 14.0;

    /// <summary>
    /// أدنى معامل لسرعة التطور الفينولوجي قبل اكتمال التبريد (1 = لا أثر). 0.8 = أثر بسيط
    /// (قرار الباحث 2026-10-17، على نمط CERES-Wheat حيث الأصناف شبه الربيعية تبدأ بمعامل ~0.7-0.9).
    /// ثابت داخلي عمداً: لا حقل جديد في الصنف فلا يمسّ صيغة الملفات المحفوظة؛ يُرفَع لاحقاً
    /// إلى معامل صنف إن ثبتت حاجة المعايرة.
    /// </summary>
    public const double MinDevelopmentFactor = 0.8;

    /// <summary>
    /// يُقدِّر حرارة ساعة معيّنة (0-23) من Tmin/Tmax اليوميين بتوزيع جيبي كامل
    /// (24 ساعة)، ذروته عند PeakHour وأدناه عند PeakHour+12 (فجراً تقريباً).
    /// تبسيط معياري شائع - لا يتطلب معرفة شروق/غروب اليوم التالي.
    /// </summary>
    private static double HourlyTemperature(double hour, double minTempC, double maxTempC)
    {
        double tmean = (maxTempC + minTempC) / 2.0;
        double amplitude = (maxTempC - minTempC) / 2.0;
        double phase = 2.0 * Math.PI * (hour - PeakHour) / 24.0;
        return tmean + amplitude * Math.Cos(phase);
    }

    /// <summary>
    /// كفاءة التبريد عند حرارة معيّنة: مثلثية، ذروتها عند منتصف [Tv_min, Tv_max].
    /// </summary>
    private static double CoolingEfficiency(double t, double tvMin, double tvMax)
    {
        if (t < tvMin || t > tvMax) return 0.0;
        double mid = (tvMin + tvMax) / 2.0;
        double eff = t <= mid ? (t - tvMin) / (mid - tvMin) : (tvMax - t) / (tvMax - mid);
        return Math.Max(0.0, Math.Min(1.0, eff));
    }

    /// <summary>
    /// يحسب ساعات البرد اليومية ومعامل Vernalization التراكمي، بتوزيع حراري
    /// ساعي مُعاد بناؤه من Tmin/Tmax - لا من متوسطهما الخام فقط.
    /// </summary>
    /// <param name="minTempC">أدنى درجة حرارة يومية</param>
    /// <param name="maxTempC">أعلى درجة حرارة يومية</param>
    /// <param name="cumulativeVernHours">ساعات البرد التراكمية حتى أمس</param>
    /// <param name="crop">معاملات المحصول (VernalizationHoursRequired)</param>
    /// <returns>(ساعات البرد اليوم، إجمالي التراكمي، معامل التأهيل 0-1)</returns>
    public static (double DailyVernHours, double CumulativeVernHours, double VernalizationFactor)
        Compute(double minTempC, double maxTempC, double cumulativeVernHours, CropParameters crop)
    {
        // الذرة والمحاصيل الصيفية: لا تبريد مطلوب
        if (crop.VernalizationHoursRequired <= 0)
            return (0.0, 0.0, 1.0);

        double tvMin = crop.VernalizationMinTempC; // -4°م
        double tvMax = crop.VernalizationMaxTempC; //  7°م

        // تكامل الكفاءة عبر 24 ساعة مُقدَّرة (بدل الاكتفاء بالمتوسط الخام) -
        // كل ساعة تُساهم بجزء (كفاءتها × ساعة واحدة) في إجمالي اليوم.
        double dailyVernHours = 0.0;
        for (int h = 0; h < 24; h++)
        {
            double hourlyTemp = HourlyTemperature(h, minTempC, maxTempC);
            dailyVernHours += CoolingEfficiency(hourlyTemp, tvMin, tvMax) * 1.0;
        }

        double newCumulative = cumulativeVernHours + dailyVernHours;

        // معامل التأهيل الفينولوجي: MinDevelopmentFactor (لم يبدأ) → 1 (اكتمل التبريد).
        // بنمط CERES/APSIM: الارتباع يُبطئ التطور الفينولوجي ولا يوقفه - القمح القاسي المتأقلم
        // (شبه ربيعي) يواصل تراكم الزمن الحراري شتاءً. النسخة السابقة كانت تبدأ من صفر فتؤخّر
        // الإشطاء ~38 يوماً والإزهار ~17 يوماً في السفيرة (حساب مباشر على طقس 2024-2025)؛
        // الحد الأدنى 0.8 يُبقي الأثر بسيطاً (~7 أيام للإشطاء، ~4 أيام للإزهار).
        double vernProgress = crop.VernalizationHoursRequired > 0
            ? Math.Min(1.0, newCumulative / crop.VernalizationHoursRequired)
            : 1.0;
        double vernFactor = crop.VernalizationHoursRequired > 0
            ? MinDevelopmentFactor + (1.0 - MinDevelopmentFactor) * vernProgress
            : 1.0;

        return (dailyVernHours, newCumulative, vernFactor);
    }
}
