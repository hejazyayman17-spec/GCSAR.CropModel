using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Interfaces;

public record WaterBalanceOutput(
    double ActualTranspirationMm,
    double ActualSoilEvaporationMm,    // ✅ تبخر مباشر من سطح التربة - منفصل عن النتح النباتي، لا يُستخدَم في نمو المحصول
    double[] LayerWaterContentMm,      // رطوبة كل طبقة بعد التحديث (مم) - كل طبقات التربة، لا المنطقة الجذرية فقط
    double WaterStressFactor,          // Ks بصيغة FAO-56 ذات المرحلتين، محسوب من المنطقة الجذرية النشطة فقط
    double RootZoneFieldCapacityMm,    // FC للمنطقة الجذرية النشطة الحالية (للتقارير وجدولة الري)
    double RootZoneWiltingPointMm,
    double RootZoneWaterContentMm);

/// <summary>
/// وحدة فرعية قابلة للاستبدال - موازنة مياه "الدلو المتدرّج" (Cascading Bucket)
/// متعددة الطبقات: كل طبقة تربة دلو مستقل، الماء الزائد عن سعتها الحقلية يفيض
/// للطبقة التالية. عمق الجذر اليومي يحدّد أي الطبقات "نشطة" (يُسحَب منها النتح
/// ويُحتسَب إجهادها) - بديل أبسط من معادلة Richards التفاضلية، يحل نفس المشكلة
/// الجوهرية (عمق جذر ديناميكي حقيقي، لا دلو ثابت واحد منذ اليوم الأول).
/// معامل الإجهاد (Ks) يتبع صيغة FAO-56 ذات المرحلتين كالسابق، لكن محسوبًا الآن
/// من المنطقة الجذرية النشطة فقط، لا العمق الكلي للتربة.
///
/// ✅ تبخر التربة العارية: يُضاف كمصدر استهلاك مستقل عن النتح النباتي، يُسحَب من
/// الطبقة العليا فقط (سطحي بطبيعته)، ولا يدخل في حساب النمو (WUE*) - اكتُشفت
/// الحاجة إليه من ملاحظة الباحث الميدانية (فاصل الري الحقيقي 5-6 أيام لا يطابق
/// تراكم fIPAR×ET0 وحدها - فجوة ~25-30% تحقَّقت رياضيًا، يسدّها التبخر المباشر).
/// </summary>
public interface IWaterBalanceModule
{
    WaterBalanceOutput Compute(
        double potentialTranspirationMm,
        double potentialSoilEvaporationMm,
        IReadOnlyList<SoilLayer> layers,
        double[] currentLayerWaterContentMm,
        double rootDepthCm,
        double precipitationMm,
        double irrigationMm,
        double allowableDepletionFraction);
}
