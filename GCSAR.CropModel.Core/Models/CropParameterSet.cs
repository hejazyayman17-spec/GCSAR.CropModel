using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.Core.Models;

/// <summary>عائلة المحصول - تحدد حدود المعاملات المناسبة (RUE وWUE* لمحصول C4 كالذرة تختلف جذريًا عن C3 كالقمح)</summary>
public enum CropFamily
{
    ForageMaize,
    Wheat
}

/// <summary>
/// محوّل يعرض CropParameters ككائن IParameterSet قابل للاستخدام من تحليل الحساسية أو
/// الواجهة. الحدود الدنيا/العليا **تتبع عائلة المحصول** (CropFamily) - معايرة الصنف
/// تحديدًا (كـ Ghota 82 داخل فئة الذرة) تتم عبر تحريك القيمة نفسها ضمن هذه الحدود،
/// لا عبر تغيير الحدود ذاتها.
/// </summary>
public class CropParameterSet : IParameterSet
{
    private readonly CropParameters _crop;
    private readonly List<(string Name, Func<double> Get, Action<double> Set, double Min, double Max)> _map;

    private static readonly Dictionary<string, (double Min, double Max)> MaizeBounds = new()
    {
        // ✅ قريبة من قيم Ghota 82 المعايرة فعليًا (راجع field-data/thesis_extraction.md)
        ["RUE"] = (2.5, 4.0),
        ["WUE_star"] = (6.0, 10.0),
        ["k_ext"] = (0.4, 0.8),
        ["SLA"] = (15, 25),
        ["SeedlingBiomass"] = (4, 15),
        ["ToptLow"] = (8, 25),
        ["ToptHigh"] = (22, 38),   // موسَّع للذرة والمناخات الحارة
        ["TmaxThreshold"] = (35, 48),
        ["MaxRootDepth"] = (60, 200),
        ["HarvestIndex"] = (0.40, 0.55),
        // ✅ عتبات GDD للأطوار - أُضيفت بطلب صريح من الباحث: نقطة انطلاق قابلة
        // للتعديل، لا مرجعية نهائية من تجربة واحدة (راجع النقاش المطوَّل حول
        // معايرة الأطوار كقلب النموذج). حدود واسعة نسبيًا تسمح باختبار حقيقي.
        // ✅ حدود GDD مُحدَّثة لتتوافق مع الاتفاقية العالمية (Tbase=10°م)
        ["BaseTemperatureC"] = (5.0, 15.0),  // ذرة: 8-12°م موثَّق
        ["GDD_Emergence"] = (60, 150),    // Ohio VE=100÷1.19
        ["GDD_Vegetative"] = (300, 700),   // Ohio V6=592÷1.19
        ["GDD_Flowering"] = (800, 1500),   // Ohio VT/R1=1420÷1.19
        ["GDD_GrainFilling"] = (1000, 1800), // Ohio R3=1830÷1.19
        ["GDD_Maturity"] = (1500, 3000)   // Ohio R6=2650÷1.19
    };

    private static readonly Dictionary<string, (double Min, double Max)> WheatBounds = new()
    {
        // ⚠️ مرجعية أولية من بحث الأدبيات (README) - غير معايرة رسميًا بعد، بخلاف الذرة
        ["RUE"] = (1.2, 2.0),
        ["WUE_star"] = (3.5, 6.5),
        ["k_ext"] = (0.35, 0.65),
        ["SLA"] = (18, 28),
        ["SeedlingBiomass"] = (3, 10),
        ["ToptLow"] = (0, 20),    // قمح/شعير: Porter-Gawith (1999)
        ["ToptHigh"] = (15, 32),   // موسَّع: 32°م للأصناف المقاومة للحر
        ["TmaxThreshold"] = (28, 45),  // موسَّع: تحمل حراري عالٍ
        ["MaxRootDepth"] = (40, 180),
        ["HarvestIndex"] = (0.35, 0.58),
        ["BaseTemperatureC"] = (0.0, 7.0),   // قمح/شعير: 0-5°م موثَّق
        ["VernalizationHoursRequired"] = (0.0, 2000.0), // نطاق واسع عمداً لتنوع Vrn-1 الجيني الهائل (Royo et al. 2020)؛ افتراضي محدَّث 2026: شعير≈450، طري≈500، قاسي≈600 - قيم انطلاق للمعايرة مقابل مشاهدة حقلية، لا مرجعية نهائية
        ["GDD_Emergence"] = (20, 150),
        ["GDD_Vegetative"] = (80, 400),
        ["GDD_Flowering"] = (400, 1100),
        ["GDD_GrainFilling"] = (600, 1300),
        ["GDD_Maturity"] = (1000, 2200)
    };

    public CropParameterSet(CropParameters crop, CropFamily family = CropFamily.ForageMaize)
    {
        _crop = crop ?? throw new ArgumentNullException(nameof(crop));
        var bounds = family == CropFamily.Wheat ? WheatBounds : MaizeBounds;

        (double Min, double Max) B(string key) => bounds[key];

        _map = new()
        {
            ("RUE", () => _crop.RadiationUseEfficiency, v => _crop.RadiationUseEfficiency = v, B("RUE").Min, B("RUE").Max),
            ("WUE_star", () => _crop.NormalizedTranspirationEfficiency, v => _crop.NormalizedTranspirationEfficiency = v, B("WUE_star").Min, B("WUE_star").Max),
            ("k_ext", () => _crop.ExtinctionCoefficient, v => _crop.ExtinctionCoefficient = v, B("k_ext").Min, B("k_ext").Max),
            ("SLA", () => _crop.SpecificLeafArea, v => _crop.SpecificLeafArea = v, B("SLA").Min, B("SLA").Max),
            ("SeedlingBiomass", () => _crop.SeedlingBiomassKgHa, v => _crop.SeedlingBiomassKgHa = v, B("SeedlingBiomass").Min, B("SeedlingBiomass").Max),
            ("ToptLow", () => _crop.OptimalTempLowC, v => _crop.OptimalTempLowC = v, B("ToptLow").Min, B("ToptLow").Max),
            ("ToptHigh", () => _crop.OptimalTempHighC, v => _crop.OptimalTempHighC = v, B("ToptHigh").Min, B("ToptHigh").Max),
            ("TmaxThreshold", () => _crop.MaxTempThresholdC, v => _crop.MaxTempThresholdC = v, B("TmaxThreshold").Min, B("TmaxThreshold").Max),
            ("MaxRootDepth", () => _crop.MaxRootDepthCm, v => _crop.MaxRootDepthCm = v, B("MaxRootDepth").Min, B("MaxRootDepth").Max),
            ("HarvestIndex", () => _crop.HarvestIndexPotential, v => _crop.HarvestIndexPotential = v, B("HarvestIndex").Min, B("HarvestIndex").Max),
            ("BaseTemperatureC", () => _crop.BaseTemperatureC, v => _crop.BaseTemperatureC = v, B("BaseTemperatureC").Min, B("BaseTemperatureC").Max),
            ("VernalizationHoursRequired", () => _crop.VernalizationHoursRequired, v => _crop.VernalizationHoursRequired = v, 0.0, 2000.0),
            ("GDD_Emergence", () => _crop.ThermalRequirements[GrowthStage.Emergence], v => _crop.ThermalRequirements[GrowthStage.Emergence] = v, B("GDD_Emergence").Min, B("GDD_Emergence").Max),
            ("GDD_Vegetative", () => _crop.ThermalRequirements[GrowthStage.Vegetative], v => _crop.ThermalRequirements[GrowthStage.Vegetative] = v, B("GDD_Vegetative").Min, B("GDD_Vegetative").Max),
            ("GDD_Flowering", () => _crop.ThermalRequirements[GrowthStage.Flowering], v => _crop.ThermalRequirements[GrowthStage.Flowering] = v, B("GDD_Flowering").Min, B("GDD_Flowering").Max),
            ("GDD_GrainFilling", () => _crop.ThermalRequirements[GrowthStage.GrainFilling], v => _crop.ThermalRequirements[GrowthStage.GrainFilling] = v, B("GDD_GrainFilling").Min, B("GDD_GrainFilling").Max),
            ("GDD_Maturity", () => _crop.ThermalRequirements[GrowthStage.Maturity], v => _crop.ThermalRequirements[GrowthStage.Maturity] = v, B("GDD_Maturity").Min, B("GDD_Maturity").Max),
        };
    }

    public IReadOnlyList<string> ParameterNames => _map.Select(m => m.Name).ToList();

    public double[] GetValues() => _map.Select(m => m.Get()).ToArray();

    public void SetValues(double[] values)
    {
        if (values.Length != _map.Count)
            throw new ArgumentException($"توقعت {_map.Count} قيمة، وردت {values.Length}");

        for (int i = 0; i < _map.Count; i++)
            _map[i].Set(values[i]);
    }

    public (double Min, double Max)[] GetBounds() => _map.Select(m => (m.Min, m.Max)).ToArray();
}
