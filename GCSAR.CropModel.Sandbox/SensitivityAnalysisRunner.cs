using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.SensitivityAnalysis;

namespace GCSAR.CropModel.Sandbox;

/// <summary>
/// هذا الملف الوحيد في كل المشروع الذي "يعرف" الثلاثة معًا: CropParameterSet (Core)،
/// SimulationEngine (Engine)، وMorrisScreening (SensitivityAnalysis). كل من الطبقات
/// الثلاث لا تعرف شيئًا عن الأخرى - الربط بينها يحدث هنا فقط، في طبقة التطبيق.
/// </summary>
public static class SensitivityAnalysisRunner
{
    public static List<MorrisResult> RunOnCurrentEngine(
        CropParameters baselineCrop,
        SoilProfile soil,
        IReadOnlyList<WeatherRecord> weather,
        IReadOnlyList<ManagementEvent> management,
        SiteLocation site,
        DateTime sowingDate,
        int trajectories = 15,
        int levels = 4,
        int? seed = 42)
    {
        // نسخة منفصلة من معاملات المحصول تُعدَّل أثناء التحليل، دون المساس بالمعاملات
        // الأساسية المستخدمة في التشغيلة الأولى (crop الأصلي في Program.cs يبقى سليمًا)
        var workingCrop = baselineCrop.Clone();
        var parameterSet = new CropParameterSet(workingCrop);

        var engine = new SimulationEngine();

        double Evaluate()
        {
            var result = engine.RunSimulation(workingCrop, soil, weather, management, site, sowingDate);
            // تشغيلة فاشلة (بارامترات غير منطقية من أحد مسارات موريس مثلًا) تُهمَل
            // بدل إيقاف التحليل كاملًا - MorrisScreening يتجاهل NaN تلقائيًا
            return result.Success ? result.FinalYieldKgHa : double.NaN;
        }

        return MorrisScreening.Run(parameterSet, Evaluate, trajectories, levels, seed);
    }
}
