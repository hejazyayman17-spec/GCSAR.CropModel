using GCSAR.CropModel.Core.Enums;

namespace GCSAR.CropModel.Core.Profiles;

/// <summary>حالة ملف الصنف: ما يُعلَن للمستخدم عن مدى الاعتماد عليه.</summary>
public enum ProfileStatus
{
    /// <summary>قيم افتراضية بلا معايرة</summary>
    Uncalibrated,
    /// <summary>مُرحَّل من الصيغة القديمة؛ مصدر القيم غير موثَّق</summary>
    LegacyUnknownProvenance,
    /// <summary>مُعايَر ببيانات حقلية موثَّقة، لم يُتحقَّق منه بعد</summary>
    Calibrated,
    /// <summary>مُعايَر ومُتحقَّق منه على بيانات مستقلة</summary>
    Validated
}

/// <summary>حالة كل مجموعة معاملات على حدة.</summary>
public enum GroupStatus { Default, Legacy, CalibratedNoStress, CalibratedWithStress }

/// <summary>اتفاقية الزمن الحراري التي اشتُقّت العتبات بموجبها (تُحفظ مع الملف لأن العتبة بلا اتفاقيتها بلا معنى).</summary>
public class ThermalTimeConvention
{
    public double BaseTemperatureC { get; set; }
    public double UpperTemperatureCapC { get; set; } = 30.0;
    public string Method { get; set; } = "linear-capped-daily";
    public string? WeatherSource { get; set; }
}

public class ThermalLimits
{
    public double OptimalTempLowC { get; set; } = 18.0;
    public double OptimalTempHighC { get; set; } = 28.0;
    public double MaxTempThresholdC { get; set; } = 38.0;
}

/// <summary>
/// قيم على مستوى النوع (مرجعية، لا تُعايَر موقعياً). في هذه المرحلة يحمل كل ملف لقطة منها؛
/// تتحول إلى مكتبة أنواع مشتركة في المرحلة التالية.
/// </summary>
public class SpeciesParameters
{
    public string Source { get; set; } = "snapshot";
    public double KcInitial { get; set; } = 0.50;
    public double KcDevelopment { get; set; } = 0.80;
    public double KcMid { get; set; } = 1.10;
    public double KcLate { get; set; } = 0.50;
    public double CanopyCoverInitialThreshold { get; set; } = 0.10;
    public double CanopyCoverMidThreshold { get; set; } = 0.70;
    public double AllowableDepletionFraction { get; set; } = 0.45;
    public double DaysToHarvestReadyAfterMaturity { get; set; } = 10.0;
    public double DailyYieldLossFractionIfHarvestDelayed { get; set; } = 0.005;
    /// <summary>حدود الحرارة النوعية؛ null = غير مُعرَّفة (القاعدة: افتراضي نوعي ما لم يثبت للصنف)</summary>
    public ThermalLimits? Limits { get; set; }
}

public class CultivarNitrogenTraits
{
    public double SpecificLeafNGreen { get; set; }
    public double SpecificLeafNSenesced { get; set; }
    public double StemNConcentrationGreen { get; set; }
    public double StemNConcentrationSenesced { get; set; }
    public double GrainNConcentration { get; set; }
    public double MaxDailyNUptakeGM2Day { get; set; }
}

public class CalibrationDataset
{
    public string Site { get; set; } = "";
    public string Season { get; set; } = "";
    public DateTime? SowingDate { get; set; }
    public string Treatment { get; set; } = "";
    /// <summary>هل كانت المعاملة بلا إجهاد (شرط معايرة إمكانية النمو)</summary>
    public bool NonLimitingTreatment { get; set; }
    public double? PlantDensityPlantsPerM2 { get; set; }
    public List<string> Observations { get; set; } = new();
}

public class ValidationMetric
{
    public string Variable { get; set; } = "";
    public int N { get; set; }
    public double Rmse { get; set; }
    public double Bias { get; set; }
    public double R2 { get; set; }
    public double D { get; set; }
}

public class CalibrationRecord
{
    /// <summary>المفاتيح: Phenology, GrowthPotential, StressResponse, Nitrogen</summary>
    public Dictionary<string, GroupStatus> Groups { get; set; } = new();
    public List<CalibrationDataset> Datasets { get; set; } = new();
    public List<ValidationMetric> Validation { get; set; } = new();
    public string? Notes { get; set; }
}

/// <summary>النطاق الذي عُوير/تُحقِّق فيه الصنف. Defined=false ⇒ غير معروف (يُعامل كاستقراء).</summary>
public class ValidityDomain
{
    public bool Defined { get; set; }
    public double? LatitudeMin { get; set; }
    public double? LatitudeMax { get; set; }
    public int? SowingDayOfYearMin { get; set; }
    public int? SowingDayOfYearMax { get; set; }
    public double? MeanTempMinC { get; set; }
    public double? MeanTempMaxC { get; set; }
    public double? PlantDensityMin { get; set; }
    public double? PlantDensityMax { get; set; }
    public List<string> TreatmentsCovered { get; set; } = new();
}

/// <summary>
/// ملف الصنف: صفات وراثية فقط + اتفاقية + سجل معايرة + نطاق صلاحية.
/// لا موقع، لا تربة، لا إدارة، لا نظام ري (مفروض بالاختبار البنيوي).
/// </summary>
public class CultivarProfile
{
    public int SchemaVersion { get; set; } = 2;
    public string ModelVersion { get; set; } = "2.0-phase1";
    public string CropName { get; set; } = "";
    public string CultivarName { get; set; } = "";
    public ProfileStatus Status { get; set; } = ProfileStatus.Uncalibrated;

    public ThermalTimeConvention Convention { get; set; } = new();

    // إمكانية النمو (تُعايَر على معاملات بلا إجهاد)
    public double RadiationUseEfficiency { get; set; }
    public double ExtinctionCoefficient { get; set; }
    public double SpecificLeafArea { get; set; }
    public double MaxLeafAreaIndex { get; set; }
    public double RelativeLeafGrowthRate { get; set; }
    public double NormalizedTranspirationEfficiency { get; set; }

    // الفينولوجيا
    public Dictionary<GrowthStage, double> ThermalRequirements { get; set; } = new();
    public double VernalizationHoursRequired { get; set; }
    public double VernalizationMaxTempC { get; set; } = 7.0;
    public double VernalizationMinTempC { get; set; } = -4.0;

    // الجذور والحصاد
    /// <summary>العمق الوراثي الأقصى؛ العمق الفعّال يُحسب وقت التشغيل من التربة</summary>
    public double GeneticMaxRootDepthCm { get; set; }
    public double HarvestIndexPotential { get; set; }
    public double HarvestIndexStressSensitivity { get; set; }

    public CultivarNitrogenTraits Nitrogen { get; set; } = new();

    /// <summary>تجاوز صنفي لحدود الحرارة؛ null = يُستعمل الافتراضي النوعي</summary>
    public ThermalLimits? LimitsOverride { get; set; }

    public SpeciesParameters Species { get; set; } = new();
    public CalibrationRecord Calibration { get; set; } = new();
    public ValidityDomain Domain { get; set; } = new();
}
