using GCSAR.CropModel.Core.Enums;

namespace GCSAR.CropModel.Core.Models;

/// <summary>
/// مشاهدة حقلية واحدة: تاريخ تقويمي فعلي لاحظ فيه الباحث دخول طور فينولوجي معيّن.
/// تُقارَن لاحقًا بالتاريخ الذي يتنبأ به المحرك لنفس الطور (أول يوم في DailyStates
/// يحمل هذا الطور) - أداة تحقق/معايرة حقيقية للاحتياجات الحرارية (GDD) لكل طور.
/// </summary>
public class PhenologyObservation
{
    public GrowthStage Stage { get; set; }
    public DateTime ObservedDate { get; set; }
}
