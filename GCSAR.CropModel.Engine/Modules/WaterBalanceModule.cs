using GCSAR.CropModel.Core.Interfaces;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// تطبيق "الدلو المتدرّج" متعدد الطبقات - راجع SOIL_WATER_DESIGN_PROPOSAL.md
/// للتصوّر الكامل. القرارات المُحسومة: توزيع سحب النتح تناسبي بين الطبقات
/// النشطة، لا تسرّب عميق (كما في النسخة أحادية الدلو السابقة)، Ks بصيغة FAO-56
/// ذات المرحلتين محسوبة من المنطقة الجذرية النشطة فقط.
///
/// ✅ تبخر التربة العارية يُسحَب من الطبقة العليا فقط (سطحي)، مستقل تمامًا عن
/// النتح النباتي (لا يدخل في حساب النمو عبر WUE*) - راجع IWaterBalanceModule.
/// </summary>
public class WaterBalanceModule : IWaterBalanceModule
{
    public WaterBalanceOutput Compute(
        double potentialTranspirationMm,
        double potentialSoilEvaporationMm,
        IReadOnlyList<SoilLayer> layers,
        double[] currentLayerWaterContentMm,
        double rootDepthCm,
        double precipitationMm,
        double irrigationMm,
        double allowableDepletionFraction)
    {
        int n = layers.Count;
        var water = (double[])currentLayerWaterContentMm.Clone();

        // ===== المرحلة ١: تسرّب متدرّج (Cascade) للمدخلات (مطر + ري) من أعلى لأسفل =====
        double incoming = precipitationMm + irrigationMm;
        for (int i = 0; i < n && incoming > 1e-9; i++)
        {
            double fcMm = layers[i].FieldCapacity * layers[i].ThicknessCm * 10.0;
            double capacity = Math.Max(0.0, fcMm - water[i]);
            double accepted = Math.Min(incoming, capacity);
            water[i] += accepted;
            incoming -= accepted;
        }
        // أي فائض متبقٍّ بعد آخر طبقة يُعتبَر تسرّبًا عميقًا ضائعًا (مبسَّط عمدًا - لا تُتبَّع)

        // ===== المرحلة ١.٥: تبخر مباشر من سطح التربة (الطبقة العليا فقط) =====
        // مستقل عن النتح - يُسحَب أولاً قبل حساب الإجهاد النباتي، لأنه فقد مائي
        // حقيقي بصرف النظر عن حالة المحصول
        //
        // ⚠️ إصلاح خلل حقيقي أثبته الباحث رقميًا: الصيغة السابقة (1−fIPAR)×ET0
        // كانت تفترض السطح دائمًا بكامل جاهزيته للتبخر، بصرف النظر عن متى رُوي
        // آخر مرة - فالري المتكرر (MAD منخفضة) كان "يُجدِّد" تبخرًا كاملاً كل مرة
        // بلا خصم، فيرفع التبخر التراكمي فعليًا ويسحب ماءً كان سيذهب للنتح. الآن
        // يُضرَب التبخر الكامن بعامل تناقص يعتمد على جفاف الطبقة العليا تحديدًا
        // (تقريب مبسَّط لمرحلتَي التبخر في FAO-56 الحقيقية: كامل فور الترطيب،
        // يتناقص تدريجيًا كلما جفّ السطح نحو نقطة الذبول).
        double actualSoilEvaporation = 0.0;
        if (n > 0 && potentialSoilEvaporationMm > 1e-9)
        {
            double fcTopMm = layers[0].FieldCapacity * layers[0].ThicknessCm * 10.0;
            double wpTopMm = layers[0].WiltingPoint * layers[0].ThicknessCm * 10.0;
            double topAvailableWater = Math.Max(1e-6, fcTopMm - wpTopMm);
            double topWetnessFraction = Math.Clamp((water[0] - wpTopMm) / topAvailableWater, 0.0, 1.0);

            double evaporationDryingFactor = topWetnessFraction; // 1.0 فور الترطيب (السعة الحقلية) → 0.0 عند نقطة الذبول
            double adjustedPotentialEvaporation = potentialSoilEvaporationMm * evaporationDryingFactor;

            double availableForEvap = Math.Max(0.0, water[0] - wpTopMm);
            actualSoilEvaporation = Math.Min(adjustedPotentialEvaporation, availableForEvap);
            water[0] -= actualSoilEvaporation;
        }

        // ===== المرحلة ٢: تحديد الطبقات "النشطة" (التي يصلها الجذر) وحساب تجميع المنطقة الجذرية =====
        double cumulativeDepth = 0.0;
        double rootZoneFcMm = 0.0, rootZoneWpMm = 0.0, rootZoneWaterMm = 0.0;
        var activeFraction = new double[n];

        for (int i = 0; i < n; i++)
        {
            double layerTop = cumulativeDepth;
            double layerBottom = cumulativeDepth + layers[i].ThicknessCm;
            cumulativeDepth = layerBottom;

            double fraction = rootDepthCm <= layerTop ? 0.0
                : rootDepthCm >= layerBottom ? 1.0
                : (rootDepthCm - layerTop) / layers[i].ThicknessCm;
            activeFraction[i] = fraction;

            double fcMm = layers[i].FieldCapacity * layers[i].ThicknessCm * 10.0;
            double wpMm = layers[i].WiltingPoint * layers[i].ThicknessCm * 10.0;

            rootZoneFcMm += fcMm * fraction;
            rootZoneWpMm += wpMm * fraction;
            rootZoneWaterMm += water[i] * fraction;
        }

        // ===== المرحلة ٣: معامل الإجهاد Ks (FAO-56 ذات المرحلتين) من المنطقة الجذرية فقط =====
        double totalAvailableWater = Math.Max(1e-6, rootZoneFcMm - rootZoneWpMm);
        double depletionMm = Math.Max(0.0, rootZoneFcMm - rootZoneWaterMm);
        double depletionFraction = depletionMm / totalAvailableWater;

        double ks = depletionFraction <= allowableDepletionFraction
            ? 1.0
            : Math.Max(0.0, (1.0 - depletionFraction) / Math.Max(1e-6, 1.0 - allowableDepletionFraction));

        double waterAboveWpInRootZone = Math.Max(0.0, rootZoneWaterMm - rootZoneWpMm);
        double actualTranspiration = Math.Min(potentialTranspirationMm * ks, waterAboveWpInRootZone);
        actualTranspiration = Math.Max(0.0, actualTranspiration);

        // ===== المرحلة ٤: سحب النتح الفعلي تناسبيًا بين الطبقات النشطة =====
        if (actualTranspiration > 1e-9 && waterAboveWpInRootZone > 1e-9)
        {
            for (int i = 0; i < n; i++)
            {
                if (activeFraction[i] <= 0) continue;
                double wpMm = layers[i].WiltingPoint * layers[i].ThicknessCm * 10.0;
                double layerAvailable = Math.Max(0.0, (water[i] - wpMm) * activeFraction[i]);
                double share = layerAvailable / waterAboveWpInRootZone;
                // الرياضيات تحدّ نفسها ذاتيًا هنا: أقصى سحب ممكن = layerAvailable بالضبط
                // (لا حاجة لحد أدنى إضافي - فرضه على طبقة جزئية النشاط كان سيُنزِل
                // الجزء غير النشط أيضًا دون مبرر فيزيائي، فأُزيل عمدًا)
                water[i] -= actualTranspiration * share;
            }
        }

        double swdf = potentialTranspirationMm > 1e-9
            ? Math.Clamp(actualTranspiration / potentialTranspirationMm, 0.0, 1.0)
            : 1.0;

        return new WaterBalanceOutput(
            actualTranspiration, actualSoilEvaporation, water, swdf,
            rootZoneFcMm, rootZoneWpMm, rootZoneWaterMm - actualTranspiration);
    }
}
