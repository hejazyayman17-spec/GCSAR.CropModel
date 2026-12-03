using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;

namespace GCSAR.CropModel.Sandbox;

/// <summary>
/// يُشغّل المحرك الحقيقي على الـ١٦ معاملة (٤ ري × ٤ تسميد) من التجربة الحقلية
/// الحقيقية لـ Ghota 82، ويحسب R² وRMSE للغلة والكتلة الحيوية - نفس المقاييس
/// التي وثَّقتها الأطروحة الأصلية لـ CropSyst (R²=0.83، RMSE=0.325 طن/هـ للغلة)،
/// لمقارنة مباشرة قابلة للنشر العلمي.
///
/// ⚠️ تبسيط موثَّق: لا نملك سجلات الري اليومية الحقيقية لموسم 2023 الأصلي - نُعيد
/// بناء جدول "الري الكامل" (I100) عبر المُجدوِل التلقائي بعتبة منخفضة (بلا إجهاد
/// فعليًا)، ثم نُدرِّج كمياته (لا توقيته) لمعاملات 80%/70%/60%.
/// </summary>
public static class CalibrationValidator
{
    public record TreatmentPoint(string IrrigationLevel, double NitrogenKgHa, double ObservedYieldTHa, double ObservedBiomassKgHa);

    public record TreatmentDetail(
        string IrrigationLevel, double NitrogenKgHa,
        double SimulatedYieldTHa, double ObservedYieldTHa,
        double SimulatedBiomassKgHa, double ObservedBiomassKgHa);

    public record ValidationResult(
        double YieldR2, double YieldRmseTHa,
        double BiomassR2, double BiomassRmseKgHa,
        List<TreatmentDetail> Details);

    // ✅ متوسطات حقيقية محسوبة من الـ٤٨ مشاهدة الخام (field-data/ghota82_field_trial.csv)
    private static readonly List<TreatmentPoint> Ghota82FieldTrial = new()
    {
        new("100", 0, 3.240, 5715.0), new("100", 50, 3.850, 6431.0), new("100", 75, 4.107, 9263.0), new("100", 100, 4.817, 11539.0),
        new("80", 0, 2.910, 6950.0), new("80", 50, 3.483, 8302.0), new("80", 75, 3.700, 8822.0), new("80", 100, 4.370, 9600.0),
        new("70", 0, 2.790, 6625.0), new("70", 50, 3.340, 7923.0), new("70", 75, 3.550, 8435.0), new("70", 100, 4.180, 8400.0),
        new("60", 0, 1.890, 4107.0), new("60", 50, 2.277, 5414.0), new("60", 75, 2.397, 5710.0), new("60", 100, 2.837, 7200.0),
    };

    public static ValidationResult ValidateAgainstGhota82FieldTrial(
        CropParameters crop, SoilProfile soil, IReadOnlyList<WeatherRecord> weather, SiteLocation site, DateTime sowingDate)
    {
        var engine = new SimulationEngine();

        // ⚠️ إصلاح خلل حقيقي: كائن المحصول قد يحمل AutoIrrigationTriggerFraction
        // من آخر ضبط يدوي لشريط الواجهة (قد يكون مرتفعًا كـ50%، أعلى من عتبة
        // الإجهاد الفسيولوجية نفسها!) - ما يُنتج جدول "ري كامل" ناقصًا جدًا فعليًا.
        // نُثبِّت عتبة منخفضة مستقلة (15%) خاصة بهذا التقرير تحديدًا، بلا تأثّر
        // بأي إعداد سابق في الواجهة.
        var fullCrop = crop.Clone();
        fullCrop.AutoIrrigationTriggerFraction = 0.15;

        // جدول "الري الكامل" (I100) - المُجدوِل التلقائي بعتبة منخفضة (بلا إجهاد فعليًا)
        var fullResult = engine.RunSimulation(
            fullCrop, soil, weather,
            new List<ManagementEvent> { new() { Date = sowingDate, Type = ManagementEventType.Sowing } },
            site, sowingDate, useAutomaticNoStressIrrigation: true);

        var baselineIrrigationEvents = fullResult.DailyStates
            .Where(d => d.IrrigationAppliedMm > 0.01)
            .Select(d => (d.Date, d.IrrigationAppliedMm))
            .ToList();

        // ⚠️ إصلاح جذري: كانت مواعيد التسميد أيامًا ثابتة (20/47/60/75) مبنية على
        // افتراض سرعة نمو قديمة - بعد إصلاح الري، المحصول ينمو أسرع فعليًا فتُستنفَد
        // كل جرعة قبل وصول التالية (شاهده الباحث كانهيار NDF متكرر لصفر في الرسم
        // البياني). الآن نستخدم **مواعيد الأطوار الفينولوجية الفعلية** من نفس
        // التشغيلة التمهيدية أعلاه (لا تشغيلة إضافية) بدل أيام مجردة.
        DateTime StageDate(GrowthStage stage) =>
            fullResult.DailyStates.FirstOrDefault(d => d.Stage == stage)?.Date ?? sowingDate;

        var vegetativeDate = StageDate(GrowthStage.Vegetative);
        var floweringDate = StageDate(GrowthStage.Flowering);
        var grainFillingDate = StageDate(GrowthStage.GrainFilling);
        var maturityDate = StageDate(GrowthStage.Maturity);
        var midGrainFillingDate = grainFillingDate.AddDays(Math.Max(0, (maturityDate - grainFillingDate).Days) / 2.0);

        var details = new List<TreatmentDetail>();

        foreach (var point in Ghota82FieldTrial)
        {
            double irrigationFraction = double.Parse(point.IrrigationLevel) / 100.0;
            var management = new List<ManagementEvent> { new() { Date = sowingDate, Type = ManagementEventType.Sowing } };

            foreach (var (date, amount) in baselineIrrigationEvents)
                management.Add(new ManagementEvent
                {
                    Date = date, Type = ManagementEventType.Irrigation,
                    AmountMm = amount * irrigationFraction
                });

            if (point.NitrogenKgHa > 0)
            {
                // نفس نسب التوزيع الحقيقية 20/40/20/20 من الأطروحة، بمواعيد الأطوار
                // الفعلية بدل أيام مجردة (بعد الإنبات/الخضري ← الإزهار ← اللبني ← الجنيني)
                management.Add(new ManagementEvent { Date = vegetativeDate, Type = ManagementEventType.Fertilization, AmountKgNHa = point.NitrogenKgHa * 0.20 });
                management.Add(new ManagementEvent { Date = floweringDate, Type = ManagementEventType.Fertilization, AmountKgNHa = point.NitrogenKgHa * 0.40 });
                management.Add(new ManagementEvent { Date = grainFillingDate, Type = ManagementEventType.Fertilization, AmountKgNHa = point.NitrogenKgHa * 0.20 });
                management.Add(new ManagementEvent { Date = midGrainFillingDate, Type = ManagementEventType.Fertilization, AmountKgNHa = point.NitrogenKgHa * 0.20 });
            }

            var result = engine.RunSimulation(crop.Clone(), soil, weather, management, site, sowingDate);

            details.Add(new TreatmentDetail(
                point.IrrigationLevel, point.NitrogenKgHa,
                result.Success ? result.FinalYieldKgHa / 1000.0 : 0.0, point.ObservedYieldTHa,
                result.Success ? result.FinalBiomassKgHa : 0.0, point.ObservedBiomassKgHa));
        }

        var obsYield = details.Select(d => d.ObservedYieldTHa).ToList();
        var simYield = details.Select(d => d.SimulatedYieldTHa).ToList();
        var obsBiomass = details.Select(d => d.ObservedBiomassKgHa).ToList();
        var simBiomass = details.Select(d => d.SimulatedBiomassKgHa).ToList();

        return new ValidationResult(
            ComputeModelEfficiency(obsYield, simYield), ComputeRmse(obsYield, simYield),
            ComputeModelEfficiency(obsBiomass, simBiomass), ComputeRmse(obsBiomass, simBiomass),
            details);
    }

    /// <summary>كفاءة النموذج (Nash-Sutcliffe) - نفس تعريف R² المُستخدَم في الأطروحة الأصلية لتقييم CropSyst</summary>
    private static double ComputeModelEfficiency(List<double> observed, List<double> simulated)
    {
        double meanObs = observed.Average();
        double ssTot = observed.Sum(o => Math.Pow(o - meanObs, 2));
        double ssRes = observed.Zip(simulated, (o, s) => Math.Pow(o - s, 2)).Sum();
        return ssTot > 1e-9 ? 1.0 - ssRes / ssTot : 0.0;
    }

    private static double ComputeRmse(List<double> observed, List<double> simulated)
    {
        double sumSq = observed.Zip(simulated, (o, s) => Math.Pow(o - s, 2)).Sum();
        return Math.Sqrt(sumSq / observed.Count);
    }
}
