namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>
/// وحدة فرعية قابلة للاستبدال - إجهاد حراري بمنحنى درجات الحرارة القاعدية الأربع
/// (Tbase, ToptLow, ToptHigh, Tmax)، مأخوذ بروح الدالة الأصلية في محلل الإجهاد
/// الحراري والبيئي الخاص بالباحث (GCSARcrops)، مُهيَّأ ليعيد معامل Ks بدلالة
/// الاتفاق (1.0 = بلا إجهاد، 0.0 = إجهاد تام) ليتوافق مع SWDF/NDF ويُدمَج معهما
/// ضربيًا: Ks_الكلي = SWDF × NDF × Ks_الحراري.
/// </summary>
public interface IThermalStressModule
{
    double Compute(
        double maxTempC,
        double minTempC,
        double baseTempC,
        double optimalTempLowC,
        double optimalTempHighC,
        double maxTempThresholdC);
}
