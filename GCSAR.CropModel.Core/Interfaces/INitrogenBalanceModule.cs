using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>
/// مخرجات موازنة الأزوت اليومية - نموذج Soltani-Sinclair (2012)
/// النبات يتتبع N يومياً في الأوراق والسيقان والحبوب (لا معادلة إحصائية).
/// </summary>
public record NitrogenBalanceOutput(
    double ActualUptakeKgHa,          // NUP: الامتصاص الفعلي اليوم (غ N/م²/يوم × ٠.٠١ لـكغ/هـ)
    double LeafNIncrementKgHa,        // INLF: زيادة N في الأوراق اليوم
    double StemNIncrementKgHa,        // INST: زيادة N في السيقان اليوم
    double LeafNRemovalKgHa,          // XNLF: سحب N من الأوراق (شيخوخة)
    double StemNRemovalKgHa,          // XNST: سحب N من السيقان
    double GrainNDemandKgHa,          // INGRN: طلب الحبوب من N
    double DailyDemandKgHa,           // ⚠️ الطلب اليومي الفعلي (أوراق+ساق قبل الإزهار،
                                       // حبوب فقط بعده) - نفس القيمة التي يُقاس عليها
                                       // NitrogenStressFactor. مصدر وحيد للحقيقة: أي
                                       // كود خارجي يحتاج "الطلب" (كالتعزيز التلقائي في
                                       // السيناريو الأمثل) يجب أن يقرأ هذا الحقل، لا أن
                                       // يُعيد اشتقاق صيغة منفصلة قد تنحرف عن هذه بصمت
                                       // (كما حدث فعلياً: صيغة سابقة كانت تتجاهل طلب
                                       // الحبوب تماماً بعد الإزهار).
    double NitrogenStressFactor,      // WSFN_N: معامل إجهاد N (0-1) على النمو
    double SoilNitrateKgHa,           // NSOL المُحدَّث بعد الامتصاص والتمعدن
    double CumulativeMineralizationKgHa);  // CNMIN: التمعدن التراكمي للتتبع

/// <summary>
/// وحدة فرعية قابلة للاستبدال - نموذج الأزوت الكامل بمنهجية Soltani-Sinclair (2012)
/// "Modeling Physiology of Crop Development, Growth and Yield" ، الفصول ١٧-١٩.
///
/// المبدأ الجوهري: يتتبع N يومياً في ثلاثة أحواض (أوراق/سيقان/حبوب) بمعاملات
/// قابلة للقياس المباشر حقلياً (SLNG، SLNS، SNCG، SNCS، GNC، MXNUP) - لا منحنى
/// إحصائي (Justes) الذي أنتج تشبّعاً مبكراً وانهياراً عند N=0. إجهاد N يُشتق من
/// العجز الفعلي في أنسجة النبات (نقص الامتصاص عن الطلب)، لا من نسبة إحصائية.
///
/// موازنة N في التربة (Sinclair-Muchow 1995): تمعدن دالة بالحرارة والرطوبة +
/// امتصاص المحصول + خسائر (تطاير عند التسميد) - بسيطة مقصودة: لا رشح ولا
/// نزع نيترجة بشكل افتراضي (شروط حمص الصيفية المروية جيدة التصريف تُقلل أهميتهما).
/// </summary>
public interface INitrogenBalanceModule
{
    /// <param name="currentLeafNKgHa">مخزون N في الأوراق حتى أمس (NLF)</param>
    /// <param name="currentStemNKgHa">مخزون N في السيقان حتى أمس (NST)</param>
    /// <param name="cumulativeGrainNKgHa">N المتراكم في الحبوب حتى أمس (NGRN)</param>
    /// <param name="soilNitrateKgHa">N المذاب في التربة المتاح للامتصاص</param>
    /// <param name="leafAreaIndex">LAI الحالي لحساب طلب N الأوراق</param>
    /// <param name="dailyLeafAreaIncrementM2M2">GLAI: الزيادة اليومية في LAI</param>
    /// <param name="dailyStemGrowthKgHa">GST: الزيادة اليومية في الساق</param>
    /// <param name="dailySeedGrowthRateKgHa">SGR: معدل نمو الحبوب</param>
    /// <param name="dailyBiomassProductionKgHa">DDMP: الإنتاج الحيوي اليومي</param>
    /// <param name="isSeedGrowthStage">هل نحن في طور الحبوب (بعد الإزهار)</param>
    /// <param name="meanTempC">متوسط درجة الحرارة اليومية للتمعدن</param>
    /// <param name="topLayerWaterFraction">FTSW1 للطبقة العليا للتمعدن</param>
    /// <param name="stemWeightKgHa">كتلة الساق الكلية الحالية</param>
    /// <param name="params">معاملات N للمحصول (Soltani-Sinclair)</param>
    NitrogenBalanceOutput Compute(
        double currentLeafNKgHa,
        double currentStemNKgHa,
        double cumulativeGrainNKgHa,
        double soilNitrateKgHa,
        double leafAreaIndex,
        double dailyLeafAreaIncrementM2M2,
        double dailyStemGrowthKgHa,
        double dailySeedGrowthRateKgHa,
        double dailyBiomassProductionKgHa,
        bool isSeedGrowthStage,
        double meanTempC,
        double topLayerWaterFraction,
        double stemWeightKgHa,
        NitrogenParameters @params,
        SoilProfile soil);
}
