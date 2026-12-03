using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// تطبيق حرفي لقاعدة جدولة الري القياسية (FAO-56): يُروى عندما يتساوى الاستهلاك
/// المائي التراكمي (ETc) مع RAW، بكمية I = RAW/efficiency تكفي لإعادة الرطوبة
/// للسعة الحقلية بالكامل.
/// </summary>
public class RawIrrigationScheduler : IIrrigationScheduler
{
    public IrrigationDecision Evaluate(
        double cumulativeEtcSinceLastIrrigationMm,
        double rawMm,
        double irrigationEfficiency)
    {
        if (cumulativeEtcSinceLastIrrigationMm < rawMm || rawMm <= 0.0)
            return new IrrigationDecision(false, 0.0);

        double amount = rawMm / Math.Max(0.01, irrigationEfficiency);
        return new IrrigationDecision(true, amount);
    }
}
