namespace GCSAR.CropModel.Core.Interfaces;

public record NitrogenTopUpDecision(bool ShouldFertilize, double AmountKgNHa);

/// <summary>
/// وحدة فرعية قابلة للاستبدال - تقرر يوميًا هل يحتاج المحصول تعزيزًا فوريًا
/// بالأزوت ضمن سيناريو "بلا إجهاد أزوتي"، وبأي كمية. القرار مبني مباشرة على
/// الفارق بين الطلب الحدّي اليومي الفعلي وما هو متاح في التربة فعليًا - نفس
/// منطق INitrogenBalanceModule تمامًا، لا محاسبة نظرية منفصلة (نتجنّب هنا عمدًا
/// الخطأ المعماري الذي وقعنا فيه أولاً مع جدولة الري).
/// </summary>
public interface INitrogenScheduler
{
    NitrogenTopUpDecision Evaluate(double incrementalDemandKgHa, double actualUptakeKgHa);
}
