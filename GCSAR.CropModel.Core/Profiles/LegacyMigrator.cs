using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Profiles;

/// <summary>
/// يحوّل ملف صنف بالصيغة القديمة (CropParameters) إلى النموذج الجديد دون فقدان أي قيمة:
/// الوراثي ← CultivarProfile، الإدارة/الري/التربة ← RunDefaults، غير المستعمل ← LegacyCarryOver.
/// </summary>
public static class LegacyMigrator
{
    public static MigratedCultivar Migrate(CropParameters c)
    {
        var n = c.NitrogenParams ?? new NitrogenParameters();
        var profile = new CultivarProfile
        {
            CropName = c.CropName,
            CultivarName = c.CultivarName,
            Status = ProfileStatus.LegacyUnknownProvenance,
            Convention = new ThermalTimeConvention
            {
                BaseTemperatureC = c.BaseTemperatureC,
                UpperTemperatureCapC = c.UpperTemperatureCapC,
                WeatherSource = null
            },
            RadiationUseEfficiency = c.RadiationUseEfficiency,
            ExtinctionCoefficient = c.ExtinctionCoefficient,
            SpecificLeafArea = c.SpecificLeafArea,
            MaxLeafAreaIndex = c.MaxLeafAreaIndex,
            RelativeLeafGrowthRate = c.RelativeLeafGrowthRate,
            NormalizedTranspirationEfficiency = c.NormalizedTranspirationEfficiency,
            ThermalRequirements = new Dictionary<Enums.GrowthStage, double>(c.ThermalRequirements),
            VernalizationHoursRequired = c.VernalizationHoursRequired,
            VernalizationMaxTempC = c.VernalizationMaxTempC,
            VernalizationMinTempC = c.VernalizationMinTempC,
            GeneticMaxRootDepthCm = c.MaxRootDepthCm,
            HarvestIndexPotential = c.HarvestIndexPotential,
            HarvestIndexStressSensitivity = c.HarvestIndexStressSensitivity,
            Nitrogen = new CultivarNitrogenTraits
            {
                SpecificLeafNGreen = n.SpecificLeafNGreen,
                SpecificLeafNSenesced = n.SpecificLeafNSenesced,
                StemNConcentrationGreen = n.StemNConcentrationGreen,
                StemNConcentrationSenesced = n.StemNConcentrationSenesced,
                GrainNConcentration = n.GrainNConcentration,
                MaxDailyNUptakeGM2Day = n.MaxDailyNUptakeGM2Day
            },
            // القيم القديمة كانت موسومة بالصنف؛ تُحفظ كتجاوز صنفي (Legacy) لا كافتراض نوعي
            LimitsOverride = new ThermalLimits
            {
                OptimalTempLowC = c.OptimalTempLowC,
                OptimalTempHighC = c.OptimalTempHighC,
                MaxTempThresholdC = c.MaxTempThresholdC
            },
            Species = new SpeciesParameters
            {
                Source = "legacy-profile-snapshot",
                KcInitial = c.KcInitial,
                KcDevelopment = c.KcDevelopment,
                KcMid = c.KcMid,
                KcLate = c.KcLate,
                CanopyCoverInitialThreshold = c.CanopyCoverInitialThreshold,
                CanopyCoverMidThreshold = c.CanopyCoverMidThreshold,
                AllowableDepletionFraction = c.AllowableDepletionFraction,
                DaysToHarvestReadyAfterMaturity = c.DaysToHarvestReadyAfterMaturity,
                DailyYieldLossFractionIfHarvestDelayed = c.DailyYieldLossFractionIfHarvestDelayed,
                Limits = null
            },
            Calibration = new CalibrationRecord
            {
                Groups = new Dictionary<string, GroupStatus>
                {
                    ["Phenology"] = GroupStatus.Legacy,
                    ["GrowthPotential"] = GroupStatus.Legacy,
                    ["StressResponse"] = GroupStatus.Legacy,
                    ["Nitrogen"] = GroupStatus.Legacy
                },
                Notes = "مُرحَّل من صيغة CropParameters القديمة؛ مصدر القيم وظروف معايرتها غير موثَّقة."
            },
            Domain = new ValidityDomain { Defined = false }
        };

        var defaults = new RunDefaults
        {
            Irrigation = new IrrigationPolicy
            {
                IrrigationEfficiency = c.IrrigationEfficiency,
                AutoIrrigationTriggerFraction = c.AutoIrrigationTriggerFraction,
                SchedulingDepthCapCm = c.ManagementRootDepthCapCm
            },
            Planting = new PlantingSettings
            {
                InitialLeafAreaIndexAtEmergence = c.InitialLeafAreaIndexAtEmergence,
                SeedlingBiomassKgHa = c.SeedlingBiomassKgHa
            },
            MineralizationLayerDepthMm = n.TopLayerDepthMm,
            Legacy = new LegacyCarryOver
            {
                SoilOrganicNPercent = n.SoilOrganicNPercent,
                FractionMineralizableN = n.FractionMineralizableN,
                SoilBulkDensityGCm3 = n.SoilBulkDensityGCm3
            }
        };
        return new MigratedCultivar { Profile = profile, Defaults = defaults };
    }
}
