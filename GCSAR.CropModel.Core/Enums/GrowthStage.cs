namespace GCSAR.CropModel.Core.Enums;

/// <summary>
/// الأطوار الفينولوجية الأساسية للمحصول.
/// يمكن توسيعها لاحقًا (مثل تقسيم Vegetative إلى مراحل فرعية) دون كسر بقية الطبقات،
/// طالما بقيت القيم الحالية موجودة.
/// </summary>
public enum GrowthStage
{
    Sowing,
    Emergence,
    Vegetative,
    Flowering,
    GrainFilling,
    Maturity
}
