namespace GCSAR.CropModel.Core.Interfaces;

public record IrrigationDecision(bool ShouldIrrigate, double AmountMm);

/// <summary>
/// وحدة فرعية قابلة للاستبدال - تقرر يوميًا هل يجب الري ضمن سيناريو "بلا إجهاد"
/// (تلقائي)، وفق منهجية RAW/ETc القياسية الكاملة (FAO-56): يُروى عند تساوي
/// الاستهلاك المائي التراكمي (Σ Kc×ET0 منذ آخر ري) مع الماء المتاح بسهولة
/// RAW = (FieldCapacity − WiltingPoint) × MAD × عمق الجذر الفعّال.
/// </summary>
public interface IIrrigationScheduler
{
    IrrigationDecision Evaluate(
        double cumulativeEtcSinceLastIrrigationMm,
        double rawMm,
        double irrigationEfficiency);
}
