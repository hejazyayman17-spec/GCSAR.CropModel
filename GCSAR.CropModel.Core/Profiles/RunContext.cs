using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Profiles;

/// <summary>سياسة/نظام الري: قرار إدارة وصفة نظام، لا صفة وراثية.</summary>
public class IrrigationPolicy
{
    public double IrrigationEfficiency { get; set; } = 0.90;
    public double AutoIrrigationTriggerFraction { get; set; } = 0.45;
    /// <summary>عمق جدولة الري (لقرار التوقيت) — منفصل عن العمق الجذري الفعلي</summary>
    public double SchedulingDepthCapCm { get; set; } = 70.0;
}

/// <summary>إعدادات الزراعة المرتبطة بالكثافة والبذرة (إدارة)</summary>
public class PlantingSettings
{
    public double InitialLeafAreaIndexAtEmergence { get; set; } = 0.0;
    public double SeedlingBiomassKgHa { get; set; } = 8.0;
}

/// <summary>
/// قيم كانت داخل ملف الصنف ولا يستعملها المحرك (يقرأ قيم التربة بدلاً منها).
/// تُحفظ حتى لا يُفقَد أي شيء في الترحيل؛ تُحذف بعد تأكيد عدم الحاجة.
/// </summary>
public class LegacyCarryOver
{
    public double SoilOrganicNPercent { get; set; }
    public double FractionMineralizableN { get; set; }
    public double SoilBulkDensityGCm3 { get; set; }
}

/// <summary>قيم الإدارة والتربة التي رافقت ملفاً قديماً؛ تُقترح كافتراضات قابلة للتعديل في وضع التنبؤ.</summary>
public class RunDefaults
{
    public IrrigationPolicy Irrigation { get; set; } = new();
    public PlantingSettings Planting { get; set; } = new();
    public double MineralizationLayerDepthMm { get; set; } = 300.0;
    public LegacyCarryOver? Legacy { get; set; }

    public void ApplyTo(SoilProfile soil) => soil.MineralizationLayerDepthMm = MineralizationLayerDepthMm;
}

public class MigratedCultivar
{
    public CultivarProfile Profile { get; set; } = new();
    public RunDefaults Defaults { get; set; } = new();
}
