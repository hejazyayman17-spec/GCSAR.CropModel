namespace GCSAR.CropModel.Core.Models;

public class SimulationResult
{
    public List<DailyState> DailyStates { get; set; } = new();

    public double FinalYieldKgHa { get; set; }
    public double FinalBiomassKgHa { get; set; }

    /// <summary>
    /// الكمية الكلية للأزوت المُضافة تلقائيًا خلال سيناريو "بلا إجهاد أزوتي" -
    /// تكشف الاحتياج الأزوتي الكلي الحقيقي للوصول للإمكانية الكامنة القصوى.
    /// تبقى 0 في التشغيل العادي (بلا سيناريو أمثل).
    /// </summary>
    public double TotalAutoAppliedNitrogenKgHa { get; set; }

    /// <summary>
    /// مجموع التبخر-نتح الفعلي الكلي (نتح+تبخر تربة) بالموسم - المقام الصحيح
    /// لإنتاجية المياه القياسية WP=الغلة/ETa (كغ/م³ بعد تحويل الوحدة).
    /// </summary>
    public double TotalActualEvapotranspirationMm { get; set; }

    /// <summary>
    /// مجموع الكتلة الحيوية النظرية من مسار النتح وحده (WUE*)، بلا أي إجهاد -
    /// "الكثافة الحيوية المرجعية" (WP*/AquaCrop، FAO-66) بكغ/هـ - حوِّلها لكغ/م²
    /// بالقسمة على 10000 عند العرض.
    /// </summary>
    public double TotalTranspirationPathBiomassKgHa { get; set; }

    // ===== الحصاد (قرار 2026-10-17): حدث ملزم يُنهي المحاكاة دائمًا =====

    /// <summary>كيف انتهت المحاكاة: حدث حصاد صريح، أو إيقاف تلقائي عند الجهوزية، أو بنهاية بيانات الطقس.</summary>
    public HarvestSource HarvestSource { get; set; } = HarvestSource.Explicit;

    /// <summary>تاريخ الحصاد الفعلي المعتمد في الحساب.</summary>
    public DateTime? HarvestDate { get; set; }

    /// <summary>
    /// نسبة امتلاء الحبوب عند الحصاد (0 قبل الإزهار → 1 عند النضج الفسيولوجي أو بعده).
    /// الغلة النهائية = الكتلة × HI × هذه النسبة (× عقوبة التأخير إن وُجدت).
    /// </summary>
    public double GrainFillProgressAtHarvest { get; set; } = 1.0;

    /// <summary>true إن حُصِد المحصول قبل النضج الفسيولوجي (غلة مخفَّضة بقاعدة امتلاء الحبوب).</summary>
    public bool HarvestedBeforeMaturity { get; set; }

    /// <summary>تنبيهات للباحث (حصاد مبكر، تأخّر الحصاد، حصاد بعد بيانات الطقس...) - تُعرَض بجانب النتائج.</summary>
    public List<string> Warnings { get; set; } = new();

    public bool Success { get; set; } = true;
    public string? ErrorMessage { get; set; }
}

/// <summary>مصدر لحظة الحصاد التي أنهت المحاكاة.</summary>
public enum HarvestSource
{
    /// <summary>حدث Harvest صريح في الإدارة.</summary>
    Explicit,
    /// <summary>إيقاف تلقائي عند الجهوزية للحصاد (النضج + أيام التجفيف).</summary>
    AutoAtReadiness,
    /// <summary>لم يقع أي منهما: انتهت بيانات الطقس (يُعامَل آخر يوم كحصاد مع تنبيه).</summary>
    EndOfWeatherData
}
