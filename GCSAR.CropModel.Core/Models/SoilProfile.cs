namespace GCSAR.CropModel.Core.Models;

public class SoilLayer
{
    public double ThicknessCm { get; set; }

    /// <summary>السعة الحقلية، كسر حجمي (v/v)</summary>
    public double FieldCapacity { get; set; }

    /// <summary>نقطة الذبول الدائم، كسر حجمي (v/v)</summary>
    public double WiltingPoint { get; set; }

    public double BulkDensityGCm3 { get; set; }

    public double InitialWaterContent { get; set; }

    public double InitialNitrateKgHa { get; set; }

    /// <summary>
    /// تمعدن الأزوت العضوي اليومي (كغ N/هـ/يوم) - إطلاق طبيعي مستمر من المادة
    /// العضوية بالتربة، مستقل عن التسميد الخارجي تمامًا. آلية حقيقية مفقودة سابقًا
    /// من النموذج - اكتُشف غيابها من فشل النموذج في تفسير غلة حقيقية معتبرة (١.٨٩
    /// طن/هـ) عند معاملة N0 الحقلية (بلا تسميد خارجي إطلاقًا) لصنف Ghota 82.
    /// ⚠️ قيمة تقديرية أولية غير معايَرة دقيقًا بعد - قابلة للتعديل.
    /// </summary>
    public double DailyMineralizationKgNHaPerDay { get; set; } = 0.0;
}

public class SoilProfile
{
    public string Name { get; set; } = string.Empty;

    public List<SoilLayer> Layers { get; set; } = new();

    public double TotalDepthCm => Layers.Sum(l => l.ThicknessCm);

    /// <summary>
    /// NORGP: نسبة N العضوي في التربة (٪) = OM٪ ÷ ١٤.
    /// القيمة الافتراضية 0.21٪ (OM≈3٪، التربة المرجعية لتجارب سلمية). قابل للتعديل من تبويب التربة.
    /// </summary>
    public double SoilOrganicNPercent { get; set; } = 0.21;

    /// <summary>
    /// FMIN: نسبة N العضوي القابل للتمعدن (Stanford-Smith 1972: 0.05-0.41).
    /// 0 = بلا تمعدن. الافتراضي 0.10 (المجال المعقول 0.08–0.15 ← نحو 22 كغ N/هـ في موسم شتاء-ربيع عند OM≈3٪).
    /// قابل للتعديل من تبويب التربة.
    /// </summary>
    public double FractionMineralizableN { get; set; } = 0.10;

    /// <summary>
    /// عمق الطبقة السطحية المُمَعدِنة للأزوت (مم). كانت تعيش سابقاً داخل ملف الصنف
    /// (NitrogenParameters.TopLayerDepthMm) وهي خاصية تربة لا صفة وراثية.
    /// </summary>
    public double MineralizationLayerDepthMm { get; set; } = 300.0;
}
