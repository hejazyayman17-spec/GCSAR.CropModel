using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Sandbox;

/// <summary>
/// قيم مرجعية عالمية موثَّقة للذرة والقمح.
/// المصادر: Sinclair-Muchow (1999)، Ritchie-Hanway (1982)، Ohio State AGF-101،
/// Soltani-Sinclair (2012)، Tanner-Sinclair (1983)، FAO-56.
///
/// ⚠️ هذه نقاط انطلاق للمعايرة — الباحث يُعدِّلها بناءً على مشاهداته الحقلية
/// وبيانات صنفه المحدد. راجع CALIBRATION_GUIDE.md للتفاصيل.
///
/// ملاحظة منهجية: تجربة Ghota 82/حمص لا تُستخدَم كمرجع في هذه القيم —
/// هي أداة مقارنة واختبار للنموذج، لا مصدر للمعاملات الافتراضية.
/// </summary>
public static partial class SampleData
{
    public static readonly DateTime SowingDate = new(2024, 7, 1);
    private const int SeasonLengthDays = 125;

    public static SiteLocation BuildSiteLocation()
    {
        return new SiteLocation
        {
            Name = "موقع افتراضي — يُعدَّل من تبويب المدخلات",
            LatitudeDegrees = 34.75,
            ElevationM = 490
        };
    }

    /// <summary>
    /// معاملات الذرة الافتراضية — قيم مرجعية عالمية موثَّقة.
    /// المصادر موثَّقة بجانب كل معامل.
    /// </summary>
    public static CropParameters BuildCropParameters()
    {
        return new CropParameters
        {
            CropName = "ذرة صفراء",
            CultivarName = "قيم مرجعية عالمية — معايَرة لصنف محدد بالأشرطة",

            // ===== كفاءة النمو =====
            // Sinclair-Muchow (1999) Adv. Agron. 65: نطاق C4: 2.8-3.8 غ/ميغاجول
            RadiationUseEfficiency = 3.2,

            // Monsi-Saeki (1953)؛ قيمة قياسية للذرة: 0.45-0.55
            ExtinctionCoefficient = 0.50,

            // Birch et al. (2003): 18-25 م²/كغ للذرة
            SpecificLeafArea = 22.0,

            // Andrade et al. (2002): LAI الأقصى للذرة 4-6 م²/م²
            MaxLeafAreaIndex = 5.0,

            // Tanner-Sinclair (1983): 7.2-7.8 للذرة C4
            NormalizedTranspirationEfficiency = 7.4,

            // ===== معاملات الأزوت (Soltani-Sinclair 2012، جدول 17.1) =====
            NitrogenParams = new()
            {
                SpecificLeafNGreen = 1.35,        // SLNG — Sinclair-Horie (1989)
                SpecificLeafNSenesced = 0.55,      // SLNS — جدول 17.1
                StemNConcentrationGreen = 0.011,   // SNCG — Plenet-Lemaire (1999)
                StemNConcentrationSenesced = 0.004,// SNCS — تقدير: 0.36×SNCG
                GrainNConcentration = 0.014,       // GNC — بروتين 8-9٪ ÷ 6.25
                MaxDailyNUptakeGM2Day = 0.30,      // MXNUP — Viets (1965)

                // تمعدن التربة — قيم تقديرية وسطية للتربة الزراعية
                // الباحث يُعدِّلها من تبويب التربة حسب تربته الفعلية
                SoilOrganicNPercent = 0.10,        // NORGP: OM=1.4٪ ÷ 14 (تربة متوسطة)
                FractionMineralizableN = 0.10,     // FMIN: Stanford-Smith (1972): وسط 0.05-0.41
                SoilBulkDensityGCm3 = 1.30,        // BD: قيمة وسطى شائعة للتربة الزراعية
                TopLayerDepthMm = 300.0            // DEP1: طبقة التمعدن النشطة
            },

            // ===== الفينولوجيا (Tbase=10°م — Ohio State AGF-101) =====
            // الاتفاقية العالمية للذرة. المصدر: Ritchie-Hanway (1982)
            BaseTemperatureC = 10.0,

            // الحرارة الكاردينالية — خاصية بيئية (Sanchez et al. 2014)
            OptimalTempLowC = 18.0,
            OptimalTempHighC = 28.0,
            MaxTempThresholdC = 38.0,
            // Ohio AGF-0101: السقف الحراري لتراكم GDD (لا الضرر المباشر)
            UpperTemperatureCapC = 30.0,  // فوقه لا يتراكم GDD إضافي (Abendroth 2011)

            // ✅ عتبات GDD — Ohio State AGF-0101 (Abendroth et al. 2011؛ Nielsen 2021)
            // القيم الأصلية: VE=100، V6=592، VT/R1=1420، R3=1830، R6=2650
            // مُصحَّحة لاتفاقيتنا (Tbase=10°م، بلا سقف 30°م):
            // في حمص الصيفي (Tmax~38°م)، نموذجنا يُراكم GDD ×1.19 أسرع من Ohio State
            // → قسمة القيم الأصلية على 1.19 للحصول على عتبات مكافئة
            ThermalRequirements = new Dictionary<GrowthStage, double>
            {
                [GrowthStage.Sowing]      = 0,
                [GrowthStage.Emergence]   = 84,    // Ohio=100 VE (Abendroth 2011)
                [GrowthStage.Vegetative]  = 497,   // Ohio=592 V6 (نقطة النمو فوق التربة)
                [GrowthStage.Flowering]   = 1193,  // Ohio=1420 VT/R1 (Tasseling/Silking)
                [GrowthStage.GrainFilling]= 1538,  // Ohio=1830 R3 (Milk — حبة لبنية)
                [GrowthStage.Maturity]    = 2227   // Ohio=2650 R6 (Black Layer — نضج فسيولوجي)
            },

            // ===== الجذر والحصاد =====
            // Dwyer-Stewart (1984): عمق جذر ذرة 120-180 سم
            MaxRootDepthCm = 150,

            // Tollenaar-Lee (2002): HI الذرة 0.45-0.55
            HarvestIndexPotential = 0.50,
            HarvestIndexStressSensitivity = 0.30,

            // عمق الجذر الإداري للجدولة (FAO-56: 0.5-0.7 م للذرة)
            ManagementRootDepthCapCm = 60,

            // الإجهاد المائي المسموح (FAO-56: MAD=0.55 للذرة)
            AllowableDepletionFraction = 0.55,
            AutoIrrigationTriggerFraction = 0.55,
            IrrigationEfficiency = 0.85,

            DaysToHarvestReadyAfterMaturity = 10.0,
            DailyYieldLossFractionIfHarvestDelayed = 0.005,

            SeedlingBiomassKgHa = 25.0,
            InitialLeafAreaIndexAtEmergence = 0.0,
            RelativeLeafGrowthRate = 0.012
        };
    }


    /// <summary>
    /// ذرة حبوب مبكرة النضج (Early Maturity Grain Maize)
    /// غلة مستهدفة: 5-7 طن/هـ | N مطلوب: 60-80 كغ/هـ (IFA 1992)
    /// مدة الموسم: 90-100 يوم | GDD إلى النضج: ~1200 (Tbase=10°م)
    /// </summary>
    public static CropParameters BuildEarlyMaizeCropParameters()
    {
        var p = BuildCropParameters();
        p.CultivarName = "ذرة حبوب مبكرة — IFA (1992): 60-80 كغ N/هـ";
        p.ThermalRequirements[GrowthStage.Flowering] = 600;
        p.ThermalRequirements[GrowthStage.GrainFilling] = 750;
        p.ThermalRequirements[GrowthStage.Maturity] = 1200;
        p.MaxLeafAreaIndex = 4.0;
        p.HarvestIndexPotential = 0.48;
        p.RadiationUseEfficiency = 2.9;
        return p;
    }

    /// <summary>
    /// ذرة حبوب متوسطة النضج (Medium Maturity Grain Maize) — القيمة الافتراضية الرئيسية
    /// غلة مستهدفة: 7-10 طن/هـ | N مطلوب: 80-150 كغ/هـ (IFA 1992)
    /// أقصى امتصاص N: 4 كغ N/هـ/يوم عند الطرد (FAO Plant Nutrition for Food Security)
    /// مدة الموسم: 100-120 يوم | GDD إلى النضج: ~1450 (Tbase=10°م)
    /// </summary>
    public static CropParameters BuildMediumMaizeCropParameters() =>
        BuildCropParameters(); // هي الافتراضية الرئيسية

    /// <summary>
    /// ذرة حبوب متأخرة النضج (Late Maturity Grain Maize)
    /// غلة مستهدفة: 10-12 طن/هـ | N مطلوب: 90-150 كغ/هـ (IFA 1992)
    /// مدة الموسم: 120-140 يوم | GDD إلى النضج: ~1700 (Tbase=10°م)
    /// </summary>
    public static CropParameters BuildLateMaizeCropParameters()
    {
        var p = BuildCropParameters();
        p.CultivarName = "ذرة حبوب متأخرة — IFA (1992): 90-150 كغ N/هـ";
        p.ThermalRequirements[GrowthStage.Flowering] = 800;
        p.ThermalRequirements[GrowthStage.GrainFilling] = 1000;
        p.ThermalRequirements[GrowthStage.Maturity] = 1700;
        p.MaxLeafAreaIndex = 6.0;
        p.HarvestIndexPotential = 0.52;
        p.RadiationUseEfficiency = 3.5;
        p.NitrogenParams = new()
        {
            SpecificLeafNGreen = 1.35, SpecificLeafNSenesced = 0.55,
            StemNConcentrationGreen = 0.011, StemNConcentrationSenesced = 0.004,
            GrainNConcentration = 0.014,
            // أقصى امتصاص N = 4 كغ N/هـ/يوم (FAO) = 0.40 غ N/م²/يوم
            MaxDailyNUptakeGM2Day = 0.40,
            SoilOrganicNPercent = 0.10, FractionMineralizableN = 0.10,
            SoilBulkDensityGCm3 = 1.30, TopLayerDepthMm = 300.0
        };
        return p;
    }

    /// <summary>
    /// ذرة علفية (Silage/Forage Maize)
    /// غلة مستهدفة: 40-60 طن/هـ مادة خضراء (~12-18 طن جافة)
    /// N مطلوب: 150-250 كغ/هـ (كتلة حيوية أعلى، HI أقل — تُحصَد قبل النضج)
    /// </summary>
    public static CropParameters BuildSilageMaizeCropParameters()
    {
        var p = BuildCropParameters();
        p.CultivarName = "ذرة علفية — تُحصَد عند 2/3 حبة لبنية (R4-R5)";
        // HI أقل: يُحصَد المحصول كله (حبوب+قش) لا الحبوب وحدها
        p.HarvestIndexPotential = 0.95; // نسبة الكتلة الحيوية الكلية المُحصَدة
        p.RadiationUseEfficiency = 3.4; // أعلى قليلاً: يُركّز على الكتلة لا الحبوب
        p.MaxLeafAreaIndex = 6.0;
        p.NitrogenParams = new()
        {
            SpecificLeafNGreen = 1.35, SpecificLeafNSenesced = 0.55,
            StemNConcentrationGreen = 0.011, StemNConcentrationSenesced = 0.004,
            GrainNConcentration = 0.014,
            MaxDailyNUptakeGM2Day = 0.40, // N/هـ/يوم أعلى للكتلة الأكبر
            SoilOrganicNPercent = 0.10, FractionMineralizableN = 0.10,
            SoilBulkDensityGCm3 = 1.30, TopLayerDepthMm = 300.0
        };
        p.DaysToHarvestReadyAfterMaturity = 0; // يُحصَد قبل النضج الكامل
        return p;
    }

    /// <summary>
    /// ذرة حلوة (Sweet Corn)
    /// تُحصَد في مرحلة الحبة اللبنية (R3) — قبل النضج الكامل
    /// N مطلوب: 80-120 كغ/هـ | موسم أقصر: 65-85 يوم
    /// </summary>
    public static CropParameters BuildSweetCornCropParameters()
    {
        var p = BuildCropParameters();
        p.CultivarName = "ذرة حلوة — تُحصَد عند مرحلة R3 (حبة لبنية)";
        p.ThermalRequirements[GrowthStage.Flowering] = 600;
        p.ThermalRequirements[GrowthStage.GrainFilling] = 750;
        // تُحصَد عند GrainFilling، لا تنتظر النضج
        p.ThermalRequirements[GrowthStage.Maturity] = 900;
        p.MaxLeafAreaIndex = 4.5;
        p.HarvestIndexPotential = 0.35; // الحبة اللبنية أقل كثافة
        p.RadiationUseEfficiency = 2.8;
        return p;
    }

    /// <summary>
    /// ذرة بيضاء (White Maize) — شائعة في إفريقيا والشرق الأوسط
    /// مشابهة للحبوب الصفراء في المعاملات، لكن GNC أعلى قليلاً (بروتين أعلى)
    /// N مطلوب: 80-120 كغ/هـ
    /// </summary>
    public static CropParameters BuildWhiteMaizeCropParameters()
    {
        var p = BuildCropParameters();
        p.CultivarName = "ذرة بيضاء — بروتين أعلى، N أعلى قليلاً";
        p.NitrogenParams = new()
        {
            SpecificLeafNGreen = 1.35, SpecificLeafNSenesced = 0.55,
            StemNConcentrationGreen = 0.011, StemNConcentrationSenesced = 0.004,
            // بروتين ذرة بيضاء ~10-11٪ مقابل 8-9٪ صفراء → GNC أعلى
            GrainNConcentration = 0.016,
            MaxDailyNUptakeGM2Day = 0.32,
            SoilOrganicNPercent = 0.10, FractionMineralizableN = 0.10,
            SoilBulkDensityGCm3 = 1.30, TopLayerDepthMm = 300.0
        };
        return p;
    }

    /// <summary>
    /// معاملات القمح الافتراضية — قيم مرجعية عالمية موثَّقة.
    /// </summary>
    public static CropParameters BuildWheatCropParameters()
    {
        return new CropParameters
        {
            CropName = "قمح",
            CultivarName = "قيم مرجعية عالمية — معايَرة لصنف محدد بالأشرطة",

            // Sinclair-Muchow (1999): C3 نطاق 1.3-2.0 غ/ميغاجول
            RadiationUseEfficiency = 1.6,

            // قيمة قياسية للقمح: 0.40-0.50
            ExtinctionCoefficient = 0.45,

            // Siddique et al. (1989): 20-25 م²/كغ للقمح
            SpecificLeafArea = 22.0,

            // Kemanian et al. (2004): LAI الأقصى للقمح 4-7 م²/م²
            MaxLeafAreaIndex = 6.0,

            // Tanner-Sinclair (1983): 5.0-6.0 للقمح C3
            NormalizedTranspirationEfficiency = 5.5,

            NitrogenParams = new()
            {
                // Soltani-Sinclair (2012) جدول 17.1 — Justes et al. (1994)
                SpecificLeafNGreen = 1.50,
                SpecificLeafNSenesced = 0.40,
                StemNConcentrationGreen = 0.015,
                StemNConcentrationSenesced = 0.005,
                GrainNConcentration = 0.015,
                MaxDailyNUptakeGM2Day = 0.25,
                SoilOrganicNPercent = 0.10,
                FractionMineralizableN = 0.10,
                SoilBulkDensityGCm3 = 1.30,
                TopLayerDepthMm = 300.0
            },

            // Porter-Gawith (1999): Tbase قمح 0-5°م
            BaseTemperatureC = 3.0,
            OptimalTempLowC = 15.0,
            OptimalTempHighC = 25.0,
            MaxTempThresholdC = 34.0,
            UpperTemperatureCapC = 25.0,  // Porter-Gawith (1999): سقف GDD القمح

            // عتبات GDD — Ritchie-Otter (1985)؛ Porter-Gawith (1999)
            ThermalRequirements = new Dictionary<GrowthStage, double>
            {
                [GrowthStage.Sowing]      = 0,
                [GrowthStage.Emergence]   = 100,
                [GrowthStage.Vegetative]  = 400,
                [GrowthStage.Flowering]   = 900,
                [GrowthStage.GrainFilling]= 1000,   // Z71: الإزهار + ~100 GDD
                [GrowthStage.Maturity]    = 1800
            },

            // Klepper et al. (1984): عمق جذر القمح 100-150 سم
            MaxRootDepthCm = 120,

            // Asseng et al. (2002): HI القمح 0.40-0.55
            HarvestIndexPotential = 0.45,
            HarvestIndexStressSensitivity = 0.35,

            // FAO-56: MAD=0.55 للقمح
            ManagementRootDepthCapCm = 60,
            AllowableDepletionFraction = 0.55,
            AutoIrrigationTriggerFraction = 0.55,
            IrrigationEfficiency = 0.85,

            DaysToHarvestReadyAfterMaturity = 14.0,
            DailyYieldLossFractionIfHarvestDelayed = 0.008,

            SeedlingBiomassKgHa = 20.0,
            InitialLeafAreaIndexAtEmergence = 0.0,
            RelativeLeafGrowthRate = 0.010
        };
    }

    public static List<WeatherRecord> BuildWeather()
    {
        // يُستخدَم فقط كبيانات احتياطية إن لم يُستورَد ملف طقس حقيقي من الواجهة
        // الأفضل دائماً: استيراد ملف طقس حقيقي من محطة الرصد
        return new List<WeatherRecord>();
    }

    public static SoilProfile BuildSoilProfile()
    {
        return new SoilProfile
        {
            Name = "تربة طينية-طمية متوسطة (قيمة مرجعية — يُعدَّل من تبويب التربة)",
            SoilOrganicNPercent = 0.10,
            FractionMineralizableN = 0.10,
            Layers = new List<SoilLayer>
            {
                new SoilLayer
                {
                    ThicknessCm = 30,
                    FieldCapacity = 0.32,
                    WiltingPoint = 0.15,
                    BulkDensityGCm3 = 1.30,
                    InitialWaterContent = 0.28,
                    InitialNitrateKgHa = 15
                },
                new SoilLayer
                {
                    ThicknessCm = 40,
                    FieldCapacity = 0.30,
                    WiltingPoint = 0.14,
                    BulkDensityGCm3 = 1.33,
                    InitialWaterContent = 0.25,
                    InitialNitrateKgHa = 8
                }
            }
        };
    }

    /// <summary>
    /// جدول إدارة افتراضي فارغ — الباحث يُضيف أحداث الري والتسميد من الواجهة
    /// </summary>

    /// <summary>
    /// قمح قاسي شتوي (Durum Wheat) — نقطة انطلاق مرجعية
    /// أصناف سورية: شام 7، شام 9
    /// N مطلوب: 80-120 كغ/هـ | موسم: ~180 يوم | زراعة: نوفمبر → مايو
    /// المراجع: Ritchie-Otter (1985)؛ ICARDA Syria data؛ Porter-Gawith (1999)
    /// </summary>
    public static CropParameters BuildDurumWheatCropParameters()
    {
        return new CropParameters
        {
            CropName = "قمح",
            CultivarName = "قمح قاسي — نقطة انطلاق مرجعية",

            // Sinclair-Muchow (1999): C3 نطاق 1.3-2.0 غ/ميغاجول
            RadiationUseEfficiency = 1.6,
            ExtinctionCoefficient = 0.45,
            SpecificLeafArea = 22.0,
            MaxLeafAreaIndex = 5.5,       // أقل من الطري (ساق أطول وأوراق أضيق)
            NormalizedTranspirationEfficiency = 5.5,  // Tanner-Sinclair (1983)

            NitrogenParams = new()
            {
                SpecificLeafNGreen = 1.50,
                SpecificLeafNSenesced = 0.40,
                StemNConcentrationGreen = 0.015,
                StemNConcentrationSenesced = 0.005,
                GrainNConcentration = 0.022,  // بروتين قاسي ~14٪ → GNC أعلى من الطري
                MaxDailyNUptakeGM2Day = 0.25,
                SoilOrganicNPercent = 0.10,
                FractionMineralizableN = 0.10,
                SoilBulkDensityGCm3 = 1.30,
                TopLayerDepthMm = 300.0
            },

            // Porter-Gawith (1999): Tbase قمح شتوي 3°م، سقف 25°م
            BaseTemperatureC = 3.0,
            UpperTemperatureCapC = 25.0,
            OptimalTempLowC = 15.0,
            OptimalTempHighC = 25.0,
            MaxTempThresholdC = 34.0,

            // ===== Vernalization — القمح الشتوي السوري =====
            // ⚠️ أُعيدت معايرتها 2026 بعد نقاش علمي موسّع: التنوع الجيني لجين Vrn-1
            // في سلالات القمح القاسي هائل (Royo et al. 2020, Frontiers in Plant
            // Science — سلالات من الهلال الخصيب، سوريا ضمنها، تحمل تردداً أعلى
            // لأليل vrn-B1 "الشتوي" مقارنة بسلالات إسبانيا/إيطاليا الأكثر ربيعية).
            // لا يوجد رقم موثّق لصنف سلمية تحديداً بعد (يتطلب تنميطاً جينياً فعلياً)،
            // لكن 1200-900 ساعة (بنطاق -4..7°م) تتجاوز عملياً ما يوفره شتاء واحد
            // بالسفيرة (تحقّق حسابي مباشر من طقس حقيقي 2024-2025) - يتناقض هذا مع
            // دليل ميداني قاطع: مزارعو المنطقة يحصدون قمحهم كل عام بموسم طبيعي واحد،
            // لا عامين. 600 ساعة نقطة انطلاق أكثر واقعية، قابلة للتعديل ضمن النطاق
            // المقبول (0-2000، انظر CropParameterSet.cs) عبر المعايرة مقابل تاريخ
            // إزهار مُشاهَد حقلياً فعلياً - يُعاد النظر بها لاحقاً إن ثبت أنها حاسمة.
            VernalizationHoursRequired = 600.0,
            VernalizationMaxTempC = 7.0,
            VernalizationMinTempC = -4.0,

            // GDD للقمح الشتوي السوري (Tbase=3°م، بلا سقف تقريباً في الشتاء)
            // مشتقة من بيانات ICARDA Syria + Ritchie-Otter (1985)
            ThermalRequirements = new Dictionary<GrowthStage, double>
            {
                [GrowthStage.Sowing]      = 0,
                [GrowthStage.Emergence]   = 70,     // خُفِّض للزراعة الشتوية السورية
                [GrowthStage.Vegetative]  = 350,    // التفرع
                [GrowthStage.Flowering]   = 1000,   // الإزهار مارس-أبريل
                [GrowthStage.GrainFilling]= 1100,   // Z71 بداية امتلاء الحبة: الإزهار + ~100 GDD (≈أسبوع؛ APSIM: 120 °Cd بقاعدة 0)
                [GrowthStage.Maturity]    = 1800    // النضج مايو
            },

            MaxRootDepthCm = 120,
            HarvestIndexPotential = 0.42,    // قاسي أقل قليلاً من الطري
            HarvestIndexStressSensitivity = 0.35,
            ManagementRootDepthCapCm = 60,
            AllowableDepletionFraction = 0.55,
            AutoIrrigationTriggerFraction = 0.55,
            IrrigationEfficiency = 0.85,
            DaysToHarvestReadyAfterMaturity = 14.0,
            DailyYieldLossFractionIfHarvestDelayed = 0.008,
            SeedlingBiomassKgHa = 20.0,
            InitialLeafAreaIndexAtEmergence = 0.05,  // ✅ نقطة انطلاق لوجستية معقولة
            RelativeLeafGrowthRate = 0.025            // ✅ رُفع من 0.010 — القمح يُفرِّع بسرعة
        };
    }

    /// <summary>
    /// قمح طري شتوي (Bread Wheat) — نقطة انطلاق مرجعية
    /// بروتين أقل (~11-12٪)، HI أعلى، أكثر مرونة في الظروف المائية
    /// </summary>
    public static CropParameters BuildBreadWheatCropParameters()
    {
        var p = BuildDurumWheatCropParameters();
        p.CultivarName = "قمح طري — نقطة انطلاق مرجعية";
        p.MaxLeafAreaIndex = 6.0;
        p.HarvestIndexPotential = 0.46;  // طري أعلى HI من القاسي
        // بروتين طري ~11٪ → GNC أقل
        p.NitrogenParams = new()
        {
            SpecificLeafNGreen = 1.50, SpecificLeafNSenesced = 0.40,
            StemNConcentrationGreen = 0.015, StemNConcentrationSenesced = 0.005,
            GrainNConcentration = 0.017,  // بروتين ~11٪
            MaxDailyNUptakeGM2Day = 0.25,
            SoilOrganicNPercent = 0.10, FractionMineralizableN = 0.10,
            SoilBulkDensityGCm3 = 1.30, TopLayerDepthMm = 300.0
        };
        // الطري يحتاج تبريداً أقل من القاسي (نسبة محفوظة، لا رقم موثّق مباشر)
        p.VernalizationHoursRequired = 500.0;
        p.InitialLeafAreaIndexAtEmergence = 0.05;
        p.RelativeLeafGrowthRate = 0.025;
        return p;
    }

    /// <summary>
    /// شعير شتوي (Winter Barley) — نقطة انطلاق مرجعية
    /// أكثر تحملاً للجفاف والملوحة، موسم أقصر (~150 يوم)
    /// Tbase=0°م (أكثر برودة من القمح)، يحتاج تبريداً أقل
    /// المراجع: Ritchie-Otter (1985)؛ FAO Barley production
    /// </summary>
    public static CropParameters BuildBarleyCropParameters()
    {
        return new CropParameters
        {
            CropName = "شعير",
            CultivarName = "شعير شتوي — نقطة انطلاق مرجعية",

            RadiationUseEfficiency = 1.5,    // أقل من القمح قليلاً
            ExtinctionCoefficient = 0.45,
            SpecificLeafArea = 24.0,
            MaxLeafAreaIndex = 5.0,
            NormalizedTranspirationEfficiency = 5.2,

            NitrogenParams = new()
            {
                SpecificLeafNGreen = 1.45,
                SpecificLeafNSenesced = 0.38,
                StemNConcentrationGreen = 0.013,
                StemNConcentrationSenesced = 0.004,
                GrainNConcentration = 0.018,  // بروتين ~12٪
                MaxDailyNUptakeGM2Day = 0.22,
                SoilOrganicNPercent = 0.10, FractionMineralizableN = 0.10,
                SoilBulkDensityGCm3 = 1.30, TopLayerDepthMm = 300.0
            },

            // Tbase أدنى من القمح — الشعير يُراكم GDD في درجات أبرد
            BaseTemperatureC = 0.0,
            UpperTemperatureCapC = 25.0,
            OptimalTempLowC = 10.0,   // الشعير يتحمل البرد أكثر
            OptimalTempHighC = 22.0,   // الشعير أقل تحملاً للحر من القمح
            MaxTempThresholdC = 32.0,

            // الشعير يحتاج تبريداً أقل من القمح — أكثر مرونة
            VernalizationHoursRequired = 450.0,  // شعير — يكتمل في ~25 يوم
            VernalizationMaxTempC = 7.0,
            VernalizationMinTempC = -4.0,

            // موسم أقصر من القمح (~150 يوم)
            ThermalRequirements = new Dictionary<GrowthStage, double>
            {
                [GrowthStage.Sowing]      = 0,
                [GrowthStage.Emergence]   = 60,
                [GrowthStage.Vegetative]  = 320,
                [GrowthStage.Flowering]   = 850,
                [GrowthStage.GrainFilling]= 970,    // Z71: الإزهار + 120 GDD (Tbase=0، APSIM)
                [GrowthStage.Maturity]    = 1550
            },

            MaxRootDepthCm = 100,
            HarvestIndexPotential = 0.43,
            HarvestIndexStressSensitivity = 0.30,
            ManagementRootDepthCapCm = 60,
            AllowableDepletionFraction = 0.60,  // أكثر تحملاً للجفاف
            AutoIrrigationTriggerFraction = 0.60,
            IrrigationEfficiency = 0.85,
            DaysToHarvestReadyAfterMaturity = 12.0,
            DailyYieldLossFractionIfHarvestDelayed = 0.007,
            SeedlingBiomassKgHa = 18.0,
            InitialLeafAreaIndexAtEmergence = 0.05,
            RelativeLeafGrowthRate = 0.028  // الشعير يُفرِّع أسرع من القمح
        };
    }

    /// <summary>
    /// قمح قاسي شام 7 — معاملات مُعايَرة من التجربة الحقلية الحقيقية
    /// المصدر: حجازي (2020)، أطروحة دكتوراه، جامعة دمشق
    /// "تقدير الفجوة البيوفيزيائية لغلة القمح في سوريا (صنف شام 7) باستخدام CropSyst"
    /// الموقع: مركز بحوث سلمية، محافظة حمص، 3 مواسم 2016-2018
    ///
    /// القيم المُعايَرة من الجداول 15 و24 من الأطروحة:
    /// - WUE* = 5.6 غ/كغ/كيلوباسكال (جدول 15، صف 1)
    /// - k = 0.59 (جدول 15، صف 5)
    /// - MaxLAI = 5.0 م²/م² (جدول 15، صف 8)
    /// - Tbase = 0°م، TmaxCutoff = 36°م (جدول 15، صفوف 15-16)
    /// - HI = 0.46 (محسوب: 4932/10777 من الجدول 10)
    /// - MaxRootDepth = 60 سم (جدول 15، صف 17)
    /// - GDD من الجدول 24 (متوسط 3 مواسم، Tbase=0°م، سلمية)
    /// </summary>
    public static CropParameters BuildSham7WheatCropParameters()
    {
        return new CropParameters
        {
            CropName = "قمح",
            CultivarName = "قمح قاسي — معايرة حجازي (2020)، سلمية",

            // ✅ من الجدول 15، صف 1: WUE* = 5.6 غ مادة جافة/كغ ماء/كيلوباسكال
            NormalizedTranspirationEfficiency = 5.6,

            // ✅ من الجدول 15، صف 5: معامل إعاقة التظليل k = 0.59
            ExtinctionCoefficient = 0.59,

            // ✅ من الجدول 15، صف 8: MaxLAI = 5 م²/م² (مقاس حقلياً: 4.9)
            MaxLeafAreaIndex = 5.0,

            // ✅ من الجدول 15، صف 2: معامل تدرج WUE = 0.45 (قيمة افتراضية أُبقيت)
            // هذا يعادل NTE scaling coefficient — نُبقيه كقيمة افتراضية

            // RUE: لم تُعايَر صراحةً في الأطروحة — نستخدم القيمة المرجعية للقمح C3
            RadiationUseEfficiency = 1.6,
            SpecificLeafArea = 22.0,

            // Soltani-Sinclair (2012) جدول 17.1 — نفس القمح القاسي
            NitrogenParams = new()
            {
                SpecificLeafNGreen = 1.50,
                SpecificLeafNSenesced = 0.40,
                StemNConcentrationGreen = 0.015,
                StemNConcentrationSenesced = 0.005,
                GrainNConcentration = 0.022,  // بروتين قاسي ~14٪
                MaxDailyNUptakeGM2Day = 0.25,
                SoilOrganicNPercent = 0.10,
                FractionMineralizableN = 0.10,
                SoilBulkDensityGCm3 = 1.30,
                TopLayerDepthMm = 300.0
            },

            // ✅ من الجدول 15، صفوف 15-16: Tbase=0°م، TmaxCutoff=36°م
            // ⚠️ ملاحظة: الأطروحة استخدمت Tbase=0 وهي اتفاقية CropSyst
            // نموذجنا يستخدم نفس الاتفاقية للشعير (Tbase=0)
            BaseTemperatureC = 0.0,
            UpperTemperatureCapC = 25.0,   // Porter-Gawith (1999) للقمح
            OptimalTempLowC = 15.0,
            OptimalTempHighC = 25.0,
            MaxTempThresholdC = 36.0,      // ✅ من الجدول 15، صف 16

            // ✅ من الجدول 24 — GDD التراكمي (Tbase=0°م، سلمية، متوسط 3 مواسم)
            // تُستخدَم مباشرةً لأن نموذجنا يستخدم نفس Tbase=0
            // ⚠️ أُعيدت معايرتها 2026 (نقاش موسّع، راجع BuildDurumWheatCropParameters
            // أعلاه للتفصيل الكامل) - 1200 كانت "تقديراً محافظاً" غير موثَّق مباشرة
            // من الأطروحة لهذا البارامتر تحديداً (بعكس بقية قيم هذه الدالة الموثَّقة
            // صراحة من جداول الأطروحة)، وثبت تناقضها مع دليل ميداني قاطع.
            VernalizationHoursRequired = 600.0,  // قاسي سلمية — أُعيد ضبطها، راجع التعليق أعلاه
            VernalizationMaxTempC = 7.0,
            VernalizationMinTempC = -4.0,

            ThermalRequirements = new Dictionary<GrowthStage, double>
            {
                [GrowthStage.Sowing]      = 0,
                [GrowthStage.Emergence]   = 30,    // Z10: خُفِّض من 44 للمناخ السوري (إنبات بعد 10 أيام)
                [GrowthStage.Vegetative]  = 477,   // Z20 إشطاء: 476.79 GDD
                [GrowthStage.Flowering]   = 1284,  // Z59 بزوغ السنبلة/إزهار: 1284 GDD
                [GrowthStage.GrainFilling]= 1911,  // Z79 نضج لبني: 1910.7 GDD
                [GrowthStage.Maturity]    = 2396   // Z94 نضج تام: 2396 GDD
            },

            // ✅ من الجدول 15، صف 17: عمق الجذر = 0.6 م = 60 سم
            MaxRootDepthCm = 60,

            // ✅ HI محسوب من الجدول 10: 4932/10777 = 0.457 ≈ 0.46
            HarvestIndexPotential = 0.46,
            HarvestIndexStressSensitivity = 0.35,

            // ✅ من الجدول 15، صف 11-12: حساسية الإجهاد
            // صف 11: حساسية إزهار = 0.17، صف 12: حساسية ملء الحبوب = 0.20

            ManagementRootDepthCapCm = 60,
            AllowableDepletionFraction = 0.50,  // RAW/TAW من الجدول 6: 25.9/51.9 = 0.50
            AutoIrrigationTriggerFraction = 0.50,
            IrrigationEfficiency = 0.85,
            DaysToHarvestReadyAfterMaturity = 14.0,
            DailyYieldLossFractionIfHarvestDelayed = 0.008,
            SeedlingBiomassKgHa = 20.0,
            InitialLeafAreaIndexAtEmergence = 0.0,
            RelativeLeafGrowthRate = 0.010
        };
    }

    public static List<ManagementEvent> BuildManagement()
    {
        return new List<ManagementEvent>();
    }
}
