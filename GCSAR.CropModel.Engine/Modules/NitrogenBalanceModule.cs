using GCSAR.CropModel.Core.Interfaces;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// نموذج موازنة الأزوت - Soltani-Sinclair (2012)، الفصول ١٧-١٩.
/// يُطبِّق Box 17.2 (NonLegumePlantN) وSoilN (Box 18.2) كاملاً بـC#.
///
/// المبدأ: النبات يتتبع N في ثلاثة أحواض:
/// - الأوراق (NLF = LAI × SLNG)
/// - السيقان (NST = WST × SNCG)
/// - الحبوب (NGRN)
///
/// إجهاد N يُشتق من عجز الامتصاص الفعلي عن الطلب — لا معادلة إحصائية.
/// التمعدن حساس للحرارة والرطوبة (معادلات ١٨.٦-١٨.١١ من Sinclair-Muchow 1995).
/// </summary>
public class NitrogenBalanceModule : INitrogenBalanceModule
{
    // ثابت تحويل الوحدات: غ N/م²/يوم → كغ N/هـ/يوم = ×١٠
    private const double GM2ToKgHa = 10.0;

    public NitrogenBalanceOutput Compute(
        double currentLeafNKgHa,
        double currentStemNKgHa,
        double cumulativeGrainNKgHa,
        double soilNitrateKgHa,
        double leafAreaIndex,
        double dailyLeafAreaIncrementM2M2,
        double dailyStemGrowthKgHa,
        double dailySeedGrowthRateKgHa,
        double dailyBiomassProductionKgHa,
        bool isSeedGrowthStage,
        double meanTempC,
        double topLayerWaterFraction,
        double stemWeightKgHa,
        NitrogenParameters p,
        SoilProfile soil)
    {
        // ===== التمعدن اليومي (المعادلات ١٨.٦-١٨.١١) =====
        // ✅ التمعدن من SoilProfile مباشرة - قابل للتعديل من واجهة المستخدم
        // p.SoilOrganicNPercent/FractionMineralizableN مُستبدَلة بقيم التربة الفعلية
        double mineralizationGM2 = ComputeMineralization(
            soilNitrateKgHa, meanTempC, topLayerWaterFraction, p, soil);
        double soilNAfterMineralization = soilNitrateKgHa + mineralizationGM2 * GM2ToKgHa;

        // ===== الطلب اليومي على N (المعادلة ١٧.١) =====
        // تحويل: GLAI (م²/م²) × SLNG (غ N/م² ورقة) × ١٠ = كغ N/هـ
        double leafNDemandKgHa = dailyLeafAreaIncrementM2M2 * p.SpecificLeafNGreen * GM2ToKgHa;
        double stemNDemandKgHa = dailyStemGrowthKgHa * p.StemNConcentrationGreen;

        double dailyDemandKgHa;
        double grainNDemandKgHa = 0.0;

        if (!isSeedGrowthStage)
        {
            // قبل الإزهار: طلب N للأوراق + السيقان (المعادلة ١٧.١)
            dailyDemandKgHa = leafNDemandKgHa + stemNDemandKgHa;
        }
        else
        {
            // بعد الإزهار: طلب الحبوب فقط (المعادلة ١٧.٣)
            grainNDemandKgHa = dailySeedGrowthRateKgHa * p.GrainNConcentration;
            dailyDemandKgHa = grainNDemandKgHa;
        }

        // ===== الامتصاص الفعلي (NUP) - محدود بـMXNUP والمتاح =====
        double mxNupKgHa = p.MaxDailyNUptakeGM2Day * GM2ToKgHa;
        double actualUptakeKgHa = Math.Min(dailyDemandKgHa, mxNupKgHa);

        // في طور الحبوب، توقف الامتصاص إن لم يكن هناك إنتاج حيوي فائض (Box 17.2)
        if (isSeedGrowthStage && dailyBiomassProductionKgHa <= 0)
            actualUptakeKgHa = 0.0;

        // الامتصاص محدود بما هو متاح في التربة
        actualUptakeKgHa = Math.Min(actualUptakeKgHa, Math.Max(0.0, soilNAfterMineralization));
        actualUptakeKgHa = Math.Max(0.0, actualUptakeKgHa);

        // ===== توزيع N على الأوراق والسيقان (خريطة تدفق ١٧.٧) =====
        double inlf = 0.0, inst = 0.0, xnlf = 0.0, xnst = 0.0;

        double stemMinNKgHa = stemWeightKgHa * p.StemNConcentrationSenesced;

        if (!isSeedGrowthStage)
        {
            DistributeVegetativeN(
                actualUptakeKgHa, currentStemNKgHa, stemMinNKgHa,
                leafNDemandKgHa, stemNDemandKgHa,
                out inlf, out inst, out xnlf, out xnst);
        }
        else
        {
            // طور الحبوب: كل N من الأوراق والسيقان (المعادلتان ١٧.٦-١٧.٧)
            double rawMobilizable = currentLeafNKgHa - leafAreaIndex * p.SpecificLeafNSenesced * GM2ToKgHa
                                  + Math.Max(0.0, currentStemNKgHa - stemMinNKgHa);
            double totalMobilizable = Math.Max(1e-9, rawMobilizable);

            double leafMobilizable = Math.Max(0.0, currentLeafNKgHa - leafAreaIndex * p.SpecificLeafNSenesced * GM2ToKgHa);
            double fxlf = Math.Clamp(leafMobilizable / totalMobilizable, 0.0, 1.0);

            // إعادة الانتقال (remobilization): الحبوب تأخذ ما لم تغطّه التربة من أوراق وسيقان النبات،
            // لكن في حدود المخزون القابل للتحرّك فعلاً (حفظ الكتلة: لا يُسحب من الحوض أكثر مما فيه).
            // سابقاً كان السحب غير محدود بالمخزون، ولا يُحتسب في معامل الإجهاد (انظر أدناه).
            double toMobilize = Math.Min(Math.Max(0.0, grainNDemandKgHa - actualUptakeKgHa),
                                         Math.Max(0.0, rawMobilizable));
            xnlf = toMobilize * fxlf;
            xnst = toMobilize * (1.0 - fxlf);
        }

        // ===== معامل الإجهاد الأزوتي =====
        // يُشتق من نسبة الامتصاص الفعلي للطلب (كالمعامل WSFG للماء تماماً)
        // في طور الحبوب يتكوّن الإمداد من امتصاص التربة + N المُعاد انتقاله من الأوراق والسيقان؛
        // فالإجهاد الحقيقي هو عجز الإمداد الكلي عن طلب الحبوب، لا عجز امتصاص التربة وحده
        // (النبات الجائع في التربة لا يُجهَد في ملء الحبوب ما دام مخزونه الداخلي يكفي).
        // قبل الإزهار يبقى المعيار امتصاص التربة كما كان.
        double nSupplyKgHa = actualUptakeKgHa + (isSeedGrowthStage ? xnlf + xnst : 0.0);
        double nitrogenStressFactor = dailyDemandKgHa > 1e-9
            ? Math.Clamp(nSupplyKgHa / dailyDemandKgHa, 0.0, 1.0)
            : 1.0;

        // ===== تحديث N في التربة =====
        double soilNUpdated = Math.Max(0.0, soilNAfterMineralization - actualUptakeKgHa);

        return new NitrogenBalanceOutput(
            ActualUptakeKgHa: actualUptakeKgHa,
            LeafNIncrementKgHa: inlf,
            StemNIncrementKgHa: inst,
            LeafNRemovalKgHa: xnlf,
            StemNRemovalKgHa: xnst,
            GrainNDemandKgHa: grainNDemandKgHa,
            DailyDemandKgHa: dailyDemandKgHa,
            NitrogenStressFactor: nitrogenStressFactor,
            SoilNitrateKgHa: soilNUpdated,
            CumulativeMineralizationKgHa: mineralizationGM2 * GM2ToKgHa);
    }

    /// <summary>
    /// خريطة تدفق Soltani-Sinclair (١٧.٧): توزيع N على الأوراق والسيقان خلال
    /// مرحلة النمو الخضري — ٣ حالات حسب مستوى N المتاح.
    /// </summary>
    private static void DistributeVegetativeN(
        double nup, double nst, double stemMinN,
        double leafDemand, double stemDemand,
        out double inlf, out double inst, out double xnlf, out double xnst)
    {
        inlf = 0.0; inst = 0.0; xnlf = 0.0; xnst = 0.0;

        if (nst <= stemMinN)
        {
            // الحالة أ: الساق وصل حده الأدنى — يستعيد أولاً من خلال تناقص الأوراق
            inst = stemMinN - nst;
            if (inst >= nup)
            {
                inlf = 0.0;
                xnlf = inst - nup;
                inst = nup;
            }
            else
            {
                inlf = Math.Min(leafDemand, nup - inst);
                xnlf = 0.0;
            }
        }
        else
        {
            // الحالة ب: الساق له احتياطي — الأوراق تحصل على ما تحتاج أولاً
            inlf = leafDemand;
            if (inlf >= nup)
            {
                inst = 0.0;
                xnst = Math.Min(inlf - nup, nst - stemMinN);
                inlf = nup + xnst;
            }
            else
            {
                inst = nup - inlf;
                xnst = 0.0;
            }
        }
    }

    /// <summary>
    /// التمعدن اليومي (المعادلات ١٨.٦-١٨.١١ من Sinclair-Muchow 1995).
    /// المخرج: غ N/م²/يوم (يُضرب ×١٠ للحصول على كغ N/هـ/يوم).
    /// </summary>
    private static double ComputeMineralization(
        double soilNitrateKgHa, double tempC, double ftsw1,
        NitrogenParameters p, SoilProfile soil)
    {
        // حساب MNORG من خصائص التربة الحقيقية (المعادلات ١٨.١٩-١٨.٢١)
        // BD من الطبقة الأولى الفعلية، لا من NitrogenParameters
        double bd = soil.Layers.Count > 0 ? soil.Layers[0].BulkDensityGCm3 : p.SoilBulkDensityGCm3;
        double soilMassGM2 = p.TopLayerDepthMm * bd * 10.0; // ÷100 لتحويل مم→سم، ×1000 للكثافة، نتيجة ×10 = سم × غ/سم³ × 100 = غ/م² ÷100
        // التحويل الصحيح: depth_mm ÷ 10 = depth_cm؛ soilMass = depth_cm × BD × 10000/10000 = depth_cm × BD (كغ/م²) × 1000 (غ/كغ)
        // depth_mm × 0.1 = depth_cm؛ soilMass_gm2 = depth_cm × BD_gcm3 × 1000
        soilMassGM2 = (p.TopLayerDepthMm / 10.0) * bd * 1000.0; // غ/م² ✅
        double nOrgGM2 = (soil.SoilOrganicNPercent / 100.0) * soilMassGM2;
        double mnOrgGM2 = nOrgGM2 * soil.FractionMineralizableN;

        // حساسية درجة الحرارة (المعادلة ١٨.٧-١٨.٨)
        double tmps = Math.Min(tempC, 35.0);
        double knMin = 24.0 * Math.Exp(17.753 - 6350.5 / (tmps + 273.0)) / 168.0;
        double kn = 1.0 - Math.Exp(-knMin);

        // حساسية الرطوبة (المعادلتان ١٨.٩-١٨.١٠)
        double rn = ftsw1 < 0.9 ? 1.111 * ftsw1 : 10.0 - 10.0 * ftsw1;
        rn = Math.Max(0.0, rn);

        double nMinGM2 = mnOrgGM2 * kn * rn;

        // تثبيط التمعدن بتركيز N العالي (المعادلة ١٨.١١)
        double nconApprox = (soilNitrateKgHa / GM2ToKgHa) / (p.TopLayerDepthMm * 1000.0);
        double inhibitionFactor = Math.Max(0.0, (0.0002 - nconApprox) / 0.0002);
        nMinGM2 *= inhibitionFactor;

        return Math.Max(0.0, nMinGM2);
    }
}
