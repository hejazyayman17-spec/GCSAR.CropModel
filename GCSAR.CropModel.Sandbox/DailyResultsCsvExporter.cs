using System.Globalization;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Sandbox;

/// <summary>
/// تصدير يومي كامل إلى CSV (يُفتح مباشرة في اكسل) - عمود لكل متغيّر حالة يومي،
/// بما فيها كميات الري والتسميد الفعلية المُطبَّقة كل يوم. الهدف: تدقيق يدوي دقيق
/// يوم بيوم لسيناريو "الأمثل" (أو أي سيناريو آخر)، كما طلب الباحث تحديدًا.
/// بلا اعتمادية خارجية عمدًا (لا مكتبة اكسل حقيقية) - نفس منطق WeatherCsvImporter.
/// </summary>
public static class DailyResultsCsvExporter
{
    public static void Export(SimulationResult result, string filePath)
    {
        var lines = new List<string>
        {
            "Date,Stage,CumulativeGDD,LAI,BiomassKgHa,SoilWaterMm,SoilNitrateKgHa," +
            "PotentialTranspirationMm,ActualTranspirationMm,SoilEvaporationMm,IrrigationAppliedMm," +
            "FertilizationAppliedKgNHa,SWDF,NDF,ThermalKs"
        };

        foreach (var d in result.DailyStates)
        {
            lines.Add(string.Join(",",
                d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                d.Stage.ToString(),
                d.CumulativeGDD.ToString("F1", CultureInfo.InvariantCulture),
                d.LeafAreaIndex.ToString("F3", CultureInfo.InvariantCulture),
                d.AbovegroundBiomassKgHa.ToString("F1", CultureInfo.InvariantCulture),
                d.SoilWaterContentMm.ToString("F1", CultureInfo.InvariantCulture),
                d.SoilNitrateKgHa.ToString("F1", CultureInfo.InvariantCulture),
                d.PotentialTranspirationMm.ToString("F2", CultureInfo.InvariantCulture),
                d.ActualTranspirationMm.ToString("F2", CultureInfo.InvariantCulture),
                d.SoilEvaporationMm.ToString("F2", CultureInfo.InvariantCulture),
                d.IrrigationAppliedMm.ToString("F1", CultureInfo.InvariantCulture),
                d.FertilizationAppliedKgNHa.ToString("F1", CultureInfo.InvariantCulture),
                d.WaterStressFactor.ToString("F3", CultureInfo.InvariantCulture),
                d.NitrogenStressFactor.ToString("F3", CultureInfo.InvariantCulture),
                d.ThermalStressFactor.ToString("F3", CultureInfo.InvariantCulture)));
        }

        lines.Add("");
        lines.Add($"Final biomass (kg/ha),{result.FinalBiomassKgHa:F1}");
        lines.Add($"Final yield (kg/ha),{result.FinalYieldKgHa:F1}");
        if (result.TotalAutoAppliedNitrogenKgHa > 0)
            lines.Add($"Total auto-applied nitrogen (kg N/ha),{result.TotalAutoAppliedNitrogenKgHa:F1}");

        File.WriteAllLines(filePath, lines);
    }
}
