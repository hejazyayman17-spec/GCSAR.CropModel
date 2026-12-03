namespace GCSAR.CropModel.Core.Models;

/// <summary>
/// معاملات نموذج الأزوت (Soltani-Sinclair 2012، الجدول ١٧.١).
/// كلها قابلة للقياس المباشر حقلياً من عينات النسيج — لا معايرة عمياء.
/// القيم الافتراضية للذرة من الجدول ١٧.١ (Sinclair-Horie 1989؛ Plenet-Lemaire 1999).
/// </summary>
public record NitrogenParameters
{
    /// <summary>SLNG: تركيز N في الأوراق الخضراء (غ N/م² ورقة)
    /// الذرة=١.٣٥، القمح=١.٥٠، فول الصويا=٢.٥٠ (جدول ١٧.١)</summary>
    public double SpecificLeafNGreen { get; init; } = 1.35;

    /// <summary>SLNS: تركيز N في الأوراق المتيبسة (غ N/م²)
    /// الذرة=٠.٥٥، القمح=٠.٤٠ — N البنيوي غير القابل للنقل</summary>
    public double SpecificLeafNSenesced { get; init; } = 0.55;

    /// <summary>SNCG: تركيز N في السيقان الخضراء (غ N/غ)
    /// الذرة=٠.٠١١، القمح=٠.٠١٥ (جدول ١٧.١)</summary>
    public double StemNConcentrationGreen { get; init; } = 0.011;

    /// <summary>SNCS: تركيز N في السيقان المتيبسة (غ N/غ) — الحد الأدنى البنيوي
    /// غير موجود للذرة في الجدول، تقديراً: ~٠.٤٠ × SNCG (نسبة القمح)</summary>
    public double StemNConcentrationSenesced { get; init; } = 0.004;

    /// <summary>GNC: تركيز N في الحبوب (غ N/غ)
    /// ذرة علفية ~٠.٠١٤ (بروتين ~٨-٩٪)؛ قمح=٠.٠١٥ (جدول ١٧.١)</summary>
    public double GrainNConcentration { get; init; } = 0.014;

    /// <summary>MXNUP: أقصى معدل امتصاص يومي للأزوت (غ N/م²/يوم)
    /// القيم العامة: ٠.٢-٠.٦ غ N/م²/يوم (Viets 1965؛ Sinclair-Amir 1992).
    /// تحويل: ١ غ N/م²/يوم = ١٠٠ كغ N/هـ/يوم</summary>
    public double MaxDailyNUptakeGM2Day { get; init; } = 0.30;

    // ===== معاملات التمعدن في التربة (الفصل ١٨) =====

    /// <summary>NORGP: نسبة N العضوية في التربة (٪)
    /// تُحسَب من: OM٪ ÷ ١٤ (نسبة C:N تقريباً ١٤).
    /// حمص/نشابية: OM~٢.٤٥٪ → NORGP~٠.١٧٪</summary>
    public double SoilOrganicNPercent { get; init; } = 0.17;

    /// <summary>FMIN: نسبة N العضوي القابل للتمعدن (٠.٠٥-٠.٤١)
    /// Stanford-Smith (1972): ٠.١٥ ناجح في USA/استراليا/الهند/إسرائيل</summary>
    public double FractionMineralizableN { get; init; } = 0.15;

    /// <summary>BD: الكثافة الظاهرية للتربة (غ/سم³) — للحساب من NORGP</summary>
    public double SoilBulkDensityGCm3 { get; init; } = 1.23;

    /// <summary>TopLayerDepthMm: عمق الطبقة العليا للنمذجة (مم)
    /// Soltani-Sinclair يوصي ٢٠٠-٦٠٠مم؛ نستخدم ٣٠٠ (طبقة التمعدن النشطة)</summary>
    public double TopLayerDepthMm { get; init; } = 300.0;
}
