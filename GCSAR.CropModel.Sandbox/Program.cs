using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.Sandbox;

// ملاحظة: المخرجات هنا بالإنجليزية عمدًا، لأن نافذة Console القديمة في ويندوز
// (conhost) لا تعرض تشكيل النص العربي بشكل صحيح دائمًا. التعليقات داخل الكود
// تبقى بالعربية كما هي - هذا يخص فقط النص المطبوع على الشاشة.

Console.WriteLine("=== GCSAR.CropModel Engine Test Run (illustrative sample data) ===");
Console.WriteLine("(Fake data - NOT a calibrated real cultivar. Purpose: verify the logic chain end-to-end)\n");

var crop = SampleData.BuildCropParameters();
var soil = SampleData.BuildSoilProfile();
var weather = SampleData.BuildWeather();
var management = SampleData.BuildManagement();
var site = SampleData.BuildSiteLocation();

var engine = new SimulationEngine();
var result = engine.RunSimulation(crop, soil, weather, management, site, SampleData.SowingDate);

if (!result.Success)
{
    Console.WriteLine($"Simulation failed: {result.ErrorMessage}");
    Console.WriteLine("\nPress any key to exit...");
    Console.ReadKey();
    return;
}

Console.WriteLine($"{"Date",-12}{"Stage",-14}{"GDD",8}{"LAI",8}{"BiomassKgHa",14}{"SoilWaterMm",14}{"SWDF",8}{"NDF",8}");
Console.WriteLine(new string('-', 92));

GrowthStage? lastStage = null;
foreach (var day in result.DailyStates)
{
    if (day.Stage != lastStage)
    {
        Console.WriteLine($">> Entered stage {day.Stage} on {day.Date:yyyy-MM-dd} (cumulative GDD = {day.CumulativeGDD:F0})");
        lastStage = day.Stage;
    }

    if ((day.Date - SampleData.SowingDate).Days % 10 == 0)
    {
        Console.WriteLine(
            $"{day.Date,-12:yyyy-MM-dd}{day.Stage,-14}{day.CumulativeGDD,8:F0}" +
            $"{day.LeafAreaIndex,8:F2}{day.AbovegroundBiomassKgHa,14:F0}" +
            $"{day.SoilWaterContentMm,14:F1}{day.WaterStressFactor,8:F2}{day.NitrogenStressFactor,8:F2}");
    }
}

Console.WriteLine(new string('-', 92));
Console.WriteLine($"\nFinal biomass: {result.FinalBiomassKgHa:F0} kg/ha");
Console.WriteLine($"Predicted yield: {result.FinalYieldKgHa:F0} kg/ha  (~ {result.FinalYieldKgHa / 1000:F2} t/ha)");

double totalNApplied = management
    .Where(m => m.Type == GCSAR.CropModel.Core.Models.ManagementEventType.Fertilization)
    .Sum(m => m.AmountKgNHa);
double nue = totalNApplied > 0 ? result.FinalYieldKgHa / totalNApplied : 0.0;
Console.WriteLine($"Nitrogen Use Efficiency (NUE): {nue:F1} kg yield / kg N applied  (total N applied: {totalNApplied:F0} kg/ha)");

double avgSwdf = result.DailyStates.Average(d => d.WaterStressFactor);
double avgNdf = result.DailyStates.Average(d => d.NitrogenStressFactor);
double avgThermal = result.DailyStates.Average(d => d.ThermalStressFactor);
Console.WriteLine($"\nAverage water stress factor (season): {avgSwdf:F2}  (1.00 = no stress)");
Console.WriteLine($"Average nitrogen stress factor (season): {avgNdf:F2}  (1.00 = no stress)");
Console.WriteLine($"Average thermal stress factor (season): {avgThermal:F2}  (1.00 = no stress)");

// ===== مقارنة: السيناريو الأمثل بلا إجهاد مائي (RAW/Kc) مقابل الجدول الحالي =====
// عتبة تشغيل إدارية منخفضة (15%) أقل من عتبة الإجهاد الفسيولوجية للمحصول (~50%
// للذرة) تضمن "بلا إجهاد" فعليًا - منفصلة تمامًا عن AllowableDepletionFraction
// (خاصية بيولوجية للمحصول تبقى ثابتة، لا تتغير مع استراتيجية الري)
crop.AutoIrrigationTriggerFraction = 0.15;
Console.WriteLine("\n\n=== Optimal No-Stress Irrigation Scenario (MAD auto-scheduling) ===");
Console.WriteLine($"(Auto-irrigation trigger = {crop.AutoIrrigationTriggerFraction:P0}, crop stress onset = {crop.AllowableDepletionFraction:P0} of TAW)");
var optimalResult = engine.RunSimulation(crop, soil, weather, management, site, SampleData.SowingDate,
    useAutomaticNoStressIrrigation: true);

if (optimalResult.Success)
{
    double optimalAvgSwdf = optimalResult.DailyStates.Average(d => d.WaterStressFactor);
    Console.WriteLine($"Optimal scenario final yield: {optimalResult.FinalYieldKgHa:F0} kg/ha  (~ {optimalResult.FinalYieldKgHa / 1000:F2} t/ha)");
    Console.WriteLine($"Optimal scenario avg water stress: {optimalAvgSwdf:F2}  (1.00 = no stress)");

    double yieldGapKgHa = optimalResult.FinalYieldKgHa - result.FinalYieldKgHa;
    double yieldGapPct = result.FinalYieldKgHa > 0 ? yieldGapKgHa / result.FinalYieldKgHa * 100.0 : 0.0;
    Console.WriteLine($"\n>>> Yield gap (optimal - actual): {yieldGapKgHa:F0} kg/ha  ({yieldGapPct:F1}% higher than current schedule)");
    Console.WriteLine(">>> This gap reflects water-management headroom only - nitrogen schedule is unchanged in both runs.");
}

// ===== سيناريو ثالث: بلا إجهاد مائي وأزوتي معًا - الإمكانية الكامنة الحقيقية =====
Console.WriteLine("\n\n=== Full Potential Scenario (No Water Stress + No Nitrogen Stress) ===");
var potentialResult = engine.RunSimulation(crop, soil, weather, management, site, SampleData.SowingDate,
    useAutomaticNoStressIrrigation: true, useAutomaticNoStressNitrogen: true);

if (potentialResult.Success)
{
    double scheduledN = management
        .Where(m => m.Type == GCSAR.CropModel.Core.Models.ManagementEventType.Fertilization)
        .Sum(m => m.AmountKgNHa);
    double trueOptimalTotalN = scheduledN + potentialResult.TotalAutoAppliedNitrogenKgHa;

    Console.WriteLine($"Potential final biomass: {potentialResult.FinalBiomassKgHa:F0} kg/ha");
    Console.WriteLine($"Potential final yield: {potentialResult.FinalYieldKgHa:F0} kg/ha  (~ {potentialResult.FinalYieldKgHa / 1000:F2} t/ha)");
    Console.WriteLine($">>> True optimal total nitrogen for zero N stress: {trueOptimalTotalN:F0} kg N/ha " +
        $"({scheduledN:F0} scheduled + {potentialResult.TotalAutoAppliedNitrogenKgHa:F0} auto top-up), " +
        $"vs. {scheduledN:F0} kg N/ha currently scheduled");

    string exportPath = Path.Combine(AppContext.BaseDirectory, "optimal_scenario_daily.csv");
    DailyResultsCsvExporter.Export(potentialResult, exportPath);
    Console.WriteLine($"\nDaily day-by-day results exported to: {exportPath}");
    Console.WriteLine("(Open directly in Excel for day-by-day auditing of irrigation dates/amounts and stress factors)");
}
else
{
    Console.WriteLine($"Optimal scenario failed: {optimalResult.ErrorMessage}");
}

// ===== تحليل الحساسية بموريس =====
Console.WriteLine("\n\n=== Morris Sensitivity Screening (all CropParameterSet parameters, dynamically read) ===");
Console.WriteLine("(Running ~15 trajectories x 6 evaluations each = ~90 simulation runs, may take a moment)\n");

var morrisResults = SensitivityAnalysisRunner.RunOnCurrentEngine(crop, soil, weather, management, site, SampleData.SowingDate);

Console.WriteLine($"{"Parameter",-16}{"MuStar",10}{"Sigma",10}{"Samples",10}");
Console.WriteLine(new string('-', 46));
foreach (var r in morrisResults.OrderByDescending(r => r.MuStar))
{
    Console.WriteLine($"{r.ParameterName,-16}{r.MuStar,10:F2}{r.Sigma,10:F2}{r.SampleCount,10}");
}

Console.WriteLine("\nMuStar = overall influence on yield (kg/ha per unit parameter change)");
Console.WriteLine("Sigma  = nonlinearity / interaction with other parameters");
Console.WriteLine("Higher MuStar with low Sigma -> safe to calibrate this parameter alone.");
Console.WriteLine("Higher MuStar with high Sigma -> interacts with others, needs careful calibration.");

// ===== منحنى استجابة الأزوت - بالمحرك الحقيقي، لا تقريب =====
Console.WriteLine("\n\n=== Nitrogen Response Curve (real engine, not approximation) ===");
var nLevels = new List<double> { 0, 50, 75, 100, 125, 150, 175, 200, 225, 250 };
var nCurve = NitrogenResponseCurveAnalyzer.Explore(crop, soil, weather, management, site, SampleData.SowingDate, nLevels);

Console.WriteLine($"{"N (kg/ha)",10}{"Biomass",12}{"Yield",10}{"NUE",8}");
Console.WriteLine(new string('-', 42));
foreach (var r in nCurve)
{
    Console.WriteLine($"{r.TotalNKgHa,10:F0}{r.BiomassKgHa,12:F0}{r.YieldKgHa,10:F0}{r.Nue,8:F1}");
}

string nCurvePath = Path.Combine(AppContext.BaseDirectory, "nitrogen_response_curve.csv");
File.WriteAllLines(nCurvePath,
    new[] { "TotalNKgHa,BiomassKgHa,YieldKgHa,NUE" }
    .Concat(nCurve.Select(r => $"{r.TotalNKgHa:F0},{r.BiomassKgHa:F1},{r.YieldKgHa:F1},{r.Nue:F2}")));
Console.WriteLine($"\nExported to: {nCurvePath}");

// ===== تقرير معايرة/تحقّق آلي - R² وRMSE مقابل ٤٨ مشاهدة حقلية حقيقية =====
Console.WriteLine("\n\n=== Automated Validation Report (vs. Real Ghota 82 Field Trial, n=16 treatment means) ===");
var validation = GCSAR.CropModel.Sandbox.CalibrationValidator.ValidateAgainstGhota82FieldTrial(
    crop, soil, weather, site, SampleData.SowingDate);

Console.WriteLine($"{"Irrigation",10}{"N (kg/ha)",10}{"Sim Yield",11}{"Obs Yield",11}{"Sim Biomass",13}{"Obs Biomass",13}");
foreach (var d in validation.Details)
{
    Console.WriteLine($"{d.IrrigationLevel + "%",10}{d.NitrogenKgHa,10:F0}{d.SimulatedYieldTHa,11:F2}{d.ObservedYieldTHa,11:F2}{d.SimulatedBiomassKgHa,13:F0}{d.ObservedBiomassKgHa,13:F0}");
}
Console.WriteLine($"\nYield:   R² (model efficiency) = {validation.YieldR2:F2}   RMSE = {validation.YieldRmseTHa:F3} t/ha");
Console.WriteLine($"Biomass: R² (model efficiency) = {validation.BiomassR2:F2}   RMSE = {validation.BiomassRmseKgHa:F0} kg/ha");

Console.WriteLine("\nPress any key to exit...");
Console.ReadKey();
