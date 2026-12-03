using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine.Helpers;

/// <summary>
/// ⚠️ FieldCapacityMm()/WiltingPointMm()/InitialWaterContentMm() (دلو واحد مُجمَّع
/// لكامل عمق التربة) أُزيلت من هنا - لم تعد مُستخدَمة بعد الانتقال لموازنة مياه
/// متعددة الطبقات مع عمق جذر ديناميكي (راجع WaterBalanceModule وSimulationEngine).
/// InitialNitrateKgHa() لا تزال نشطة (موازنة الأزوت لم تتغيّر بهذه اللبنة).
/// </summary>
public static class SoilProfileExtensions
{
    public static double InitialNitrateKgHa(this SoilProfile soil) =>
        soil.Layers.Sum(l => l.InitialNitrateKgHa);

    public static double TotalDailyMineralizationKgNHa(this SoilProfile soil) =>
        soil.Layers.Sum(l => l.DailyMineralizationKgNHaPerDay);
}
