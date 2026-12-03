using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// معامل الإجهاد الحراري Ks (1=بلا إجهاد، 0=إجهاد تام).
///
/// ✅ إصلاح منهجي: البرودة تحت ToptHigh لا تُعامَل كإجهاد حراري —
/// بطء النمو في البرد مُمثَّل بانخفاض GDD اليومي، لا بتقليل Ks.
/// الإجهاد الحراري يبدأ فقط فوق ToptHigh (حرارة مفرطة تضر بالإنزيمات).
/// المرجع: Ritchie-Otter (1985)؛ Porter-Gawith (1999).
/// </summary>
public class ThermalStressModule : IThermalStressModule
{
    public double Compute(
        double maxTempC,
        double minTempC,
        double baseTempC,
        double optimalTempLowC,
        double optimalTempHighC,
        double maxTempThresholdC)
    {
        double tMean = (maxTempC + minTempC) / 2.0;

        // ما دون ToptHigh: بلا إجهاد حراري
        // البرودة يُعبِّر عنها GDD المنخفض — لا عقوبة Ks إضافية
        if (tMean <= optimalTempHighC)
            return 1.0;

        // إجهاد تام فوق عتبة الضرر
        if (tMean >= maxTempThresholdC)
            return 0.0;

        // إجهاد خطي بين ToptHigh وTmaxThreshold
        double range = maxTempThresholdC - optimalTempHighC;
        double stressFraction = range <= 0 ? 1.0 : (tMean - optimalTempHighC) / range;
        return Math.Clamp(1.0 - stressFraction, 0.0, 1.0);
    }
}
