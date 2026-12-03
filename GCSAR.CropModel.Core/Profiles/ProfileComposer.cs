using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Profiles;

/// <summary>
/// يركّب معاملات التشغيل التي يستهلكها المحرك من مصادرها المنفصلة:
/// الصنف (وراثي) + سياسة الري + إعدادات الزراعة + التربة.
/// في المرحلة الأولى يبقى المحرك يستهلك CropParameters كما هو (بوابة المطابقة الحرفية)؛
/// يقرأ من المصادر المنفصلة مباشرة في المرحلة الثانية.
/// </summary>
public static class ProfileComposer
{
    public static CropParameters Compose(
        CultivarProfile p, IrrigationPolicy irrigation, PlantingSettings planting,
        SoilProfile soil, LegacyCarryOver? legacy = null)
    {
        var limits = p.LimitsOverride ?? p.Species.Limits ?? new ThermalLimits();
        var nd = new NitrogenParameters();
        var np = new NitrogenParameters
        {
            SpecificLeafNGreen = p.Nitrogen.SpecificLeafNGreen,
            SpecificLeafNSenesced = p.Nitrogen.SpecificLeafNSenesced,
            StemNConcentrationGreen = p.Nitrogen.StemNConcentrationGreen,
            StemNConcentrationSenesced = p.Nitrogen.StemNConcentrationSenesced,
            GrainNConcentration = p.Nitrogen.GrainNConcentration,
            MaxDailyNUptakeGM2Day = p.Nitrogen.MaxDailyNUptakeGM2Day,
            SoilOrganicNPercent = legacy?.SoilOrganicNPercent ?? nd.SoilOrganicNPercent,
            FractionMineralizableN = legacy?.FractionMineralizableN ?? nd.FractionMineralizableN,
            SoilBulkDensityGCm3 = legacy?.SoilBulkDensityGCm3 ?? nd.SoilBulkDensityGCm3,
            TopLayerDepthMm = soil.MineralizationLayerDepthMm
        };
        var s = p.Species;
        return new CropParameters
        {
            CropName = p.CropName,
            CultivarName = p.CultivarName,
            RadiationUseEfficiency = p.RadiationUseEfficiency,
            ExtinctionCoefficient = p.ExtinctionCoefficient,
            SpecificLeafArea = p.SpecificLeafArea,
            MaxLeafAreaIndex = p.MaxLeafAreaIndex,
            RelativeLeafGrowthRate = p.RelativeLeafGrowthRate,
            InitialLeafAreaIndexAtEmergence = planting.InitialLeafAreaIndexAtEmergence,
            SeedlingBiomassKgHa = planting.SeedlingBiomassKgHa,
            NormalizedTranspirationEfficiency = p.NormalizedTranspirationEfficiency,
            NitrogenParams = np,
            BaseTemperatureC = p.Convention.BaseTemperatureC,
            UpperTemperatureCapC = p.Convention.UpperTemperatureCapC,
            VernalizationHoursRequired = p.VernalizationHoursRequired,
            VernalizationMaxTempC = p.VernalizationMaxTempC,
            VernalizationMinTempC = p.VernalizationMinTempC,
            OptimalTempLowC = limits.OptimalTempLowC,
            OptimalTempHighC = limits.OptimalTempHighC,
            MaxTempThresholdC = limits.MaxTempThresholdC,
            ThermalRequirements = new Dictionary<Enums.GrowthStage, double>(p.ThermalRequirements),
            MaxRootDepthCm = p.GeneticMaxRootDepthCm,
            HarvestIndexPotential = p.HarvestIndexPotential,
            HarvestIndexStressSensitivity = p.HarvestIndexStressSensitivity,
            DaysToHarvestReadyAfterMaturity = s.DaysToHarvestReadyAfterMaturity,
            DailyYieldLossFractionIfHarvestDelayed = s.DailyYieldLossFractionIfHarvestDelayed,
            KcInitial = s.KcInitial,
            KcDevelopment = s.KcDevelopment,
            KcMid = s.KcMid,
            KcLate = s.KcLate,
            CanopyCoverInitialThreshold = s.CanopyCoverInitialThreshold,
            CanopyCoverMidThreshold = s.CanopyCoverMidThreshold,
            IrrigationEfficiency = irrigation.IrrigationEfficiency,
            AllowableDepletionFraction = s.AllowableDepletionFraction,
            AutoIrrigationTriggerFraction = irrigation.AutoIrrigationTriggerFraction,
            ManagementRootDepthCapCm = irrigation.SchedulingDepthCapCm
        };
    }

    /// <summary>تركيب مكافئ للصيغة القديمة تماماً (الافتراضات المرافقة للملف المرحَّل)، ويُطبِّق افتراضات التربة على soil.</summary>
    public static CropParameters ComposeLegacyEquivalent(MigratedCultivar m, SoilProfile soil)
    {
        m.Defaults.ApplyTo(soil);
        return Compose(m.Profile, m.Defaults.Irrigation, m.Defaults.Planting, soil, m.Defaults.Legacy);
    }
}
