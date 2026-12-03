using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Interfaces;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine.Modules;

namespace GCSAR.CropModel.Engine.Calibration;

public enum FindingSeverity { Info, Warning, Error }

public record CalibrationFinding(FindingSeverity Severity, string Code, string Message);

/// <summary>حدود معقولية اختيارية مصدرها نوع المحصول (لا موقعاً بعينه).</summary>
public record PlausibilityBounds(double? MinCycleDays = null, double? MaxCycleDays = null, double MinStageGapDays = 2.0);

public class PhenologyDerivation
{
    public Dictionary<GrowthStage, double> Thresholds { get; } = new();
    public Dictionary<GrowthStage, int> DaysFromSowing { get; } = new();
    public List<CalibrationFinding> Findings { get; } = new();
    public bool HasErrors => Findings.Any(f => f.Severity == FindingSeverity.Error);

    /// <summary>يكتب العتبات المشتقة في معاملات المحصول (الأطوار المُشاهَدة فقط؛ Sowing=0).</summary>
    public void ApplyTo(CropParameters crop)
    {
        if (HasErrors) throw new InvalidOperationException("لا يمكن تطبيق عتبات مشتقة من مدخلات فيها أخطاء.");
        crop.ThermalRequirements[GrowthStage.Sowing] = 0.0;
        foreach (var kv in Thresholds) crop.ThermalRequirements[kv.Key] = kv.Value;
    }
}

/// <summary>
/// يشتق عتبات الحرارة التراكمية لكل طور من تواريخ الأطوار المُشاهَدة:
/// العتبة = الحرارة الفعّالة المتراكمة عند تاريخ المشاهدة، محسوبة بالموديولات نفسها
/// وبالترتيب نفسه الذي يتبعه المحرك (فينولوجيا + ارتباع)، فلا توجد صيغة ثانية قد تنحرف.
/// </summary>
public static class PhenologyCalibrator
{
    static readonly GrowthStage[] Order =
        { GrowthStage.Emergence, GrowthStage.Vegetative, GrowthStage.Flowering, GrowthStage.GrainFilling, GrowthStage.Maturity };

    public static PhenologyDerivation Derive(
        IReadOnlyList<WeatherRecord> weather, DateTime sowingDate,
        IReadOnlyDictionary<GrowthStage, DateTime> observed, CropParameters crop,
        PlausibilityBounds? bounds = null, IPhenologyModule? phenology = null)
    {
        var res = new PhenologyDerivation();
        void Add(FindingSeverity s, string code, string msg) => res.Findings.Add(new(s, code, msg));
        phenology ??= new PhenologyModule();

        var sow = sowingDate.Date;
        var obs = Order.Where(observed.ContainsKey).Select(s => (stage: s, date: observed[s].Date)).ToList();
        if (obs.Count == 0) { Add(FindingSeverity.Error, "NO_OBSERVATIONS", "لا توجد تواريخ أطوار مُشاهَدة."); return res; }

        var w = weather.Where(x => x.Date.Date >= sow).OrderBy(x => x.Date).ToList();
        foreach (var o in obs)
        {
            if (o.date < sow) Add(FindingSeverity.Error, "BEFORE_SOWING", $"تاريخ {o.stage} ({o.date:yyyy-MM-dd}) قبل تاريخ البذار ({sow:yyyy-MM-dd}).");
            else if (w.Count == 0 || o.date > w[^1].Date.Date) Add(FindingSeverity.Error, "OUTSIDE_WEATHER", $"تاريخ {o.stage} ({o.date:yyyy-MM-dd}) خارج تغطية بيانات الطقس.");
        }
        for (int i = 1; i < obs.Count; i++)
        {
            if (obs[i].date < obs[i - 1].date)
                Add(FindingSeverity.Error, "ORDER", $"ترتيب الأطوار غير زمني: {obs[i].stage} ({obs[i].date:yyyy-MM-dd}) قبل {obs[i - 1].stage} ({obs[i - 1].date:yyyy-MM-dd}).");
            else if (obs[i].date == obs[i - 1].date)
                Add(FindingSeverity.Warning, "SAME_DAY", $"{obs[i - 1].stage} و{obs[i].stage} في اليوم نفسه ({obs[i].date:yyyy-MM-dd}).");
        }
        if (res.HasErrors) return res;

        if (observed.TryGetValue(GrowthStage.Emergence, out var em) && em.Date == sow)
            Add(FindingSeverity.Warning, "EMERGENCE_ON_SOWING_DAY", "الإنبات المُشاهَد في يوم البذار نفسه غير ممكن فيزيولوجياً (يحتاج عادةً عدة أيام)؛ راجع التاريخين.");

        // مسح يومي بنفس حلقة المحرك
        var wanted = obs.ToDictionary(o => o.stage, o => o.date);
        double cum = 0.0, cumVern = 0.0;
        double? emergenceThr = crop.ThermalRequirements.TryGetValue(GrowthStage.Emergence, out var e0) ? e0 : null;
        bool emergenceDerived = false;
        foreach (var d in w)
        {
            var (_, newVernCum, newVernFactor) = VernalizationModule.Compute(d.MinTempC, d.MaxTempC, cumVern, crop);
            cumVern = newVernCum;
            bool beforeEmergence = emergenceDerived ? cum < emergenceThr!.Value : (emergenceThr == null || cum < emergenceThr);
            double vern = beforeEmergence ? 1.0 : newVernFactor;
            cum = phenology.Advance(cum, d.MaxTempC, d.MinTempC, crop.BaseTemperatureC, crop.ThermalRequirements, crop.UpperTemperatureCapC, vern).CumulativeGDD;

            foreach (var kv in wanted.Where(k => k.Value == d.Date.Date).ToList())
            {
                res.Thresholds[kv.Key] = cum;
                res.DaysFromSowing[kv.Key] = (d.Date.Date - sow).Days;
                if (kv.Key == GrowthStage.Emergence) { emergenceThr = cum; emergenceDerived = true; }
                wanted.Remove(kv.Key);
            }
            if (wanted.Count == 0) break;
        }

        // فحوص ما بعد الاشتقاق
        var min = bounds?.MinStageGapDays ?? 2.0;
        for (int i = 1; i < obs.Count; i++)
        {
            double gap = (obs[i].date - obs[i - 1].date).Days;
            if (gap > 0 && gap < min)
                Add(FindingSeverity.Warning, "SHORT_GAP", $"الفاصل بين {obs[i - 1].stage} و{obs[i].stage} {gap:0} يوم فقط.");
            if (res.Thresholds[obs[i].stage] <= res.Thresholds[obs[i - 1].stage] && obs[i].date > obs[i - 1].date)
                Add(FindingSeverity.Warning, "EQUAL_THRESHOLD", $"عتبتا {obs[i - 1].stage} و{obs[i].stage} متساويتان (أيام بلا حرارة فعّالة بينهما)؛ سيبدأ الطور اللاحق في الأقدم منهما.");
        }
        if (observed.TryGetValue(GrowthStage.Maturity, out var mat) && bounds != null)
        {
            double cycle = (mat.Date - sow).Days;
            if ((bounds.MinCycleDays != null && cycle < bounds.MinCycleDays) || (bounds.MaxCycleDays != null && cycle > bounds.MaxCycleDays))
                Add(FindingSeverity.Warning, "CYCLE_OUT_OF_RANGE", $"طول الدورة {cycle:0} يوماً خارج المعتاد للمحصول ({bounds.MinCycleDays}-{bounds.MaxCycleDays}). تأكد أن تاريخ النضج فسيولوجي لا حصاداً مبكراً.");
        }
        if (crop.VernalizationHoursRequired > 0)
            Add(FindingSeverity.Info, "VERN_DEPENDENCY", "العتبات المشتقة تعتمد على معاملات الارتباع الحالية؛ إن تغيّرت تُعاد المعايرة.");
        Add(FindingSeverity.Info, "CONVENTION", $"الاتفاقية: Tbase={crop.BaseTemperatureC}°م، السقف={crop.UpperTemperatureCapC}°م. العتبات صالحة بها فقط.");
        return res;
    }
}
