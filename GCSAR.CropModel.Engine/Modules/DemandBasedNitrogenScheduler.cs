using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// تعزيز أزوتي فوري بالفارق الدقيق فقط بين الطلب الحدّي اليومي والامتصاص الفعلي -
/// يضمن NDF=1.00 كل يوم (بلا إجهاد أزوتي إطلاقًا)، ويكشف الكمية الكلية الحقيقية
/// اللازمة للوصول للإمكانية الكامنة القصوى.
/// </summary>
public class DemandBasedNitrogenScheduler : INitrogenScheduler
{
    public NitrogenTopUpDecision Evaluate(double incrementalDemandKgHa, double actualUptakeKgHa)
    {
        double shortfall = incrementalDemandKgHa - actualUptakeKgHa;
        return shortfall > 1e-6
            ? new NitrogenTopUpDecision(true, shortfall)
            : new NitrogenTopUpDecision(false, 0.0);
    }
}
