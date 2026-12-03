using GCSAR.CropModel.Core.Enums;

namespace GCSAR.CropModel.Core.Interfaces;

public record PhenologyOutput(GrowthStage Stage, double CumulativeGDD);

/// <summary>وحدة فرعية قابلة للاستبدال داخل طبقة Engine - تتبع الأطوار الفينولوجية</summary>
public interface IPhenologyModule
{
    PhenologyOutput Advance(
        double previousCumulativeGDD,
        double maxTempC,
        double minTempC,
        double baseTempC,
        IReadOnlyDictionary<GrowthStage, double> thermalRequirements,
        double upperTempCapC = 30.0,
        double vernalizationFactor = 1.0);
}
