using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>
/// العقد الأساسي لأي محرك محاكاة. طبقتا المعايرة وتحليل الحساسية تعملان ضد
/// هذه الواجهة فقط، دون معرفة تفاصيل التنفيذ الداخلي (خطوة يومية، Richards، إلخ).
/// هذا يعني أنك تستطيع لاحقًا استبدال محرك كامل بآخر (مثلاً نسخة مبسطة للاختبار
/// السريع مقابل نسخة كاملة دقيقة) دون تغيير سطر واحد في السنسيتيفيتي أو المعايرة.
/// </summary>
public interface ISimulationEngine
{
    /// <param name="useAutomaticNoStressIrrigation">
    /// إن كانت true، يتجاهل المحرك أحداث الري في management ويولّد جدول ري تلقائيًا
    /// بلا إجهاد مائي وفق منهجية RAW/ETc القياسية (FAO-56): تراكم Kc×ET0 يوميًا
    /// يُقارَن بـRAW = (FC−WP)×MAD×عمق الجذر الفعّال - راجع
    /// CropParameters.AutoIrrigationTriggerFraction. أحداث التسميد في management
    /// تبقى كما هي بغض النظر عن هذا الخيار (إلا إن فُعِّل useAutomaticNoStressNitrogen أيضًا).
    /// </param>
    /// <param name="useAutomaticNoStressNitrogen">
    /// إن كانت true، يضيف المحرك تعزيزًا أزوتيًا فوريًا كل يوم يحتاج فيه المحصول
    /// أكثر مما هو متاح في التربة، فيمنع أي إجهاد أزوتي (NDF=1.00 دائمًا) - يكشف
    /// إجمالي الاحتياج الأزوتي الحقيقي عبر SimulationResult.TotalAutoAppliedNitrogenKgHa.
    /// </param>
    /// <param name="stopAtMaturityIfNoHarvestEvent">
    /// إن كانت true (الافتراضي) ولا يوجد حدث Harvest صريح في management، تتوقف المحاكاة
    /// تلقائيًا عند "الجهوزية للحصاد" (النضج الفسيولوجي + DaysToHarvestReadyAfterMaturity).
    /// حدث Harvest الصريح (إن وُجد) له الأولوية دائمًا فوق هذا الخيار.
    ///
    /// الحصاد ملزم دائمًا (قرار 2026-10-17): المحاكاة تنتهي إما بحدث صريح، أو بإيقاف
    /// تلقائي عند الجهوزية، أو - إن لم يقع أي منهما - بنهاية بيانات الطقس مع تنبيه في
    /// SimulationResult.Warnings. ويُحدَّد المصدر في SimulationResult.HarvestSource.
    ///
    /// قاعدة الحصاد المبكر: عند الحصاد قبل النضج الفسيولوجي تُخفَّض الغلة بنسبة امتلاء
    /// الحبوب (صفر قبل الإزهار، ثم خطيًا بالزمن الحراري حتى النضج) - راجع
    /// SimulationResult.GrainFillProgressAtHarvest.
    /// </param>
    SimulationResult RunSimulation(
        CropParameters cropParameters,
        SoilProfile soil,
        IReadOnlyList<WeatherRecord> weather,
        IReadOnlyList<ManagementEvent> management,
        SiteLocation site,
        DateTime sowingDate,
        bool useAutomaticNoStressIrrigation = false,
        bool useAutomaticNoStressNitrogen = false,
        bool stopAtMaturityIfNoHarvestEvent = true);
}
