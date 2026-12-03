using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Models;

/// <summary>
/// معاملات الصنف الثابتة (مدخلات المعايرة) - المكافئ المفاهيمي لملف .crp في كروب سيست.
/// هذه القيم هي بالضبط ما تستهدفه المعايرة وتحليل الحساسية بموريس.
/// </summary>
public class CropParameters
{
    public string CropName { get; set; } = string.Empty;
    public string CultivarName { get; set; } = string.Empty;

    // -- الإشعاع --
    /// <summary>كفاءة استخدام الإشعاع RUE، غ كتلة حيوية / ميغاجول إشعاع معترَض</summary>
    public double RadiationUseEfficiency { get; set; }

    /// <summary>معامل الإخماد k في معادلة بير-لامبرت (ثابت افتراضيًا في هذه البنية)</summary>
    public double ExtinctionCoefficient { get; set; }

    /// <summary>المساحة الورقية النوعية SLA، م2/كغ</summary>
    public double SpecificLeafArea { get; set; }

    public double MaxLeafAreaIndex { get; set; }

    /// <summary>
    /// معدل نمو نسبي لمساحة الورقة بدلالة الزمن الحراري (لكل وحدة GDD)، يقود منحنى
    /// توسّع لوجستي (Logistic) للـ LAI أثناء الطور الخضري - مستقل عن التمثيل الضوئي
    /// اليومي المقيَّد، بدل اشتقاق LAI من الكتلة الحيوية مباشرة (كان هذا مصدر اختناق
    /// حقيقي: كلا مساري النمو الحيوي مقيَّدان أصلًا بـ fIPAR، فلا يمكن أن يقودا
    /// توسّع الغطاء نفسه دون حلقة مفرغة بطيئة جدًا).
    /// </summary>
    public double RelativeLeafGrowthRate { get; set; } = 0.0125;

    /// <summary>
    /// مساحة ورقية ابتدائية عند الإنبات - اختياري. إن تُركت 0 (الافتراضي)، تُشتق
    /// تلقائيًا من SeedlingBiomassKgHa × SpecificLeafArea، مما يعيد لـ SLA دورًا
    /// فيزيولوجيًا حقيقيًا (تحديد نقطة انطلاق منحنى LAI اللوجستي) دون إعادة خلق
    /// حلقة "لا نمو بلا LAI" التي أُصلحت سابقًا. ضع قيمة موجبة هنا فقط لتجاوز
    /// هذا الاشتقاق يدويًا.
    /// </summary>
    public double InitialLeafAreaIndexAtEmergence { get; set; } = 0.0;

    /// <summary>
    /// كتلة احتياطي البذرة المُعبّأة عند الإنبات (كغ/هـ) - تُستخدَم مع SLA لاشتقاق
    /// مساحة الورقة الابتدائية. قيمة نموذجية للذرة: ٦-١٢ كغ/هـ حسب وزن البذرة
    /// وكثافة الزراعة.
    /// </summary>
    public double SeedlingBiomassKgHa { get; set; } = 8.0;

    // -- الماء --
    /// <summary>كفاءة استخدام النتح المنسوبة إلى VPD (WUE*)، كغ/هـ لكل مم نتح</summary>
    public double NormalizedTranspirationEfficiency { get; set; }

    // ===== معاملات الأزوت (Soltani-Sinclair 2012، جدول ١٧.١) =====
    // استُبدل نهج Justes بنموذج فيزيولوجي كامل - معاملات قابلة للقياس المباشر
    public NitrogenParameters NitrogenParams { get; set; } = new();



    // -- الفينولوجيا --
    public double BaseTemperatureC { get; set; }

    /// <summary>
    /// السقف الحراري الأعلى لتراكم GDD (°م) — Ohio State AGF-0101 (Abendroth 2011).
    /// الذرة: 30°م | القمح والشعير: 25°م (Porter-Gawith 1999).
    /// </summary>
    public double UpperTemperatureCapC { get; set; } = 30.0;

    // ===== التبريد الشتوي (Vernalization) =====
    // Chouard (1960)؛ Ritchie-Otter (1985)؛ Porter-Gawith (1999)
    // الذرة لا تحتاج تبريداً → VernalizationHoursRequired = 0 (معطَّل)

    /// <summary>
    /// عدد "ساعات البرد الفعّالة" المطلوبة لاكتمال التبريد الشتوي. كل ساعة تُحتسَب بكفاءة
    /// مثلثية (0-1) داخل [Tv_min, Tv_max] من حرارة ساعية مُعاد بناؤها من Tmin/Tmax
    /// (راجع VernalizationModule). القيم الافتراضية الحالية في SampleData: قمح قاسي 600
    /// | طري 500 | شعير 450 - نقاط انطلاق مرجعية تحتاج معايرة لكل صنف.
    /// 0 = المحصول لا يحتاج تبريداً (الذرة والمحاصيل الصيفية).
    /// المصدر: Ritchie-Otter (1985)؛ Yan-Wallace (1998).
    /// </summary>
    public double VernalizationHoursRequired { get; set; } = 0.0;

    /// <summary>
    /// الحد الأعلى لدرجة الحرارة الفعّالة في التبريد (°م).
    /// Porter-Gawith (1999): Tv_max = 7°م للقمح والشعير.
    /// تُحتسَب ساعات البرد من التوزيع الجيبي لحرارة اليوم (لا من المتوسط اليومي الخام).
    /// </summary>
    public double VernalizationMaxTempC { get; set; } = 7.0;

    /// <summary>
    /// الحد الأدنى لدرجة الحرارة الفعّالة في التبريد (°م).
    /// Porter-Gawith (1999): Tv_min = -4°م (أدنى منها التبريد يتوقف).
    /// </summary>
    public double VernalizationMinTempC { get; set; } = -4.0;

    /// <summary>
    /// درجات الحرارة القاعدية الأربع لمنحنى الإجهاد الحراري (Tbase أعلاه +
    /// النطاق الأمثل والحد الأقصى). القيم الافتراضية هنا مأخوذة من قاعدة بيانات
    /// GCSARcrops.Models.Crop للذرة العامة (GetCorn) - **تقديرية غير معايرة بعد
    /// خصيصًا لـ Ghota 82**، بخلاف BaseTemperatureC الحقيقية المعايرة أعلاه.
    /// </summary>
    public double OptimalTempLowC { get; set; } = 18.0;
    public double OptimalTempHighC { get; set; } = 28.0;
    public double MaxTempThresholdC { get; set; } = 38.0;

    /// <summary>الاحتياج الحراري التراكمي (GDD) الذي يبدأ عنده كل طور</summary>
    public Dictionary<GrowthStage, double> ThermalRequirements { get; set; } = new();

    // -- الجذور ودليل الحصاد --
    public double MaxRootDepthCm { get; set; }
    public double HarvestIndexPotential { get; set; }
    public double HarvestIndexStressSensitivity { get; set; }

    /// <summary>
    /// أيام إضافية بعد النضج الفسيولوجي (اكتمال ThermalRequirements[Maturity])
    /// حتى "الجهوزية الفعلية للحصاد" (انخفاض رطوبة الحبوب لمستوى عملي) - فترة
    /// تجفيف طبيعية، لا نمو حيوي إضافي. القيمة الافتراضية تقدير عام شائع
    /// للحبوب، غير معايَرة لصنف بعينه.
    /// </summary>
    public double DaysToHarvestReadyAfterMaturity { get; set; } = 10.0;

    /// <summary>
    /// نسبة فقد يومية في الغلة (لا الكتلة الحيوية) إن تأخّر حدث الحصاد الصريح
    /// عن تاريخ "الجهوزية للحصاد" أعلاه - فقد حقلي حقيقي (نهش طيور، تفتّح
    /// قرون/سنابل، تعرّض جوي) لا توقّفًا في النمو. الغلة لا تزيد بعد هذه النقطة،
    /// بل تتناقص تدريجيًا. قيمة تقديرية عامة (0.5%/يوم)، غير معايَرة.
    /// </summary>
    public double DailyYieldLossFractionIfHarvestDelayed { get; set; } = 0.005;

    // -- منحنى معامل المحصول (Kc) وجدولة الري التلقائية بلا إجهاد --
    // القيم الافتراضية هنا هي قيم Ghota 82 الموثَّقة (أطروحة جوليانا، FAO-56)
    // ⚠️ توضيح (مراجعة 2026-10): معاملات Kc الأربعة وعتبتا الغطاء أدناه **غير مستخدمة**
    // حاليًا في حلقة المحاكاة. الجدولة التلقائية الفعلية في SimulationEngine تقيس
    // الاستنفاذ الحقيقي لماء التربة في المنطقة الجذرية مباشرةً (مقارنته بـ
    // AutoIrrigationTriggerFraction)، والنتح الكامن = fIPAR × ET0 (لا Kc×ET0).
    // أُبقيت الحقول للتوافق مع ملفات الأصناف المحفوظة، ولا تُغيّر نتيجة المحاكاة.
    /// <summary>Kc من الزراعة حتى تغطية 10% من سطح التربة</summary>
    public double KcInitial { get; set; } = 0.50;
    /// <summary>Kc أثناء النمو الخضري النشط (10% إلى 70-75% تغطية)</summary>
    public double KcDevelopment { get; set; } = 0.80;
    /// <summary>Kc عند الإزهار وامتلاء الحبوب (ذروة التغطية)</summary>
    public double KcMid { get; set; } = 1.10;
    /// <summary>Kc من النضج حتى الحصاد</summary>
    public double KcLate { get; set; } = 0.50;

    /// <summary>نسبة اعتراض الإشعاع (fIPAR) التي تُعتبَر عندها التغطية الأرضية 10% - عتبة الانتقال من Kc الابتدائي</summary>
    public double CanopyCoverInitialThreshold { get; set; } = 0.10;
    /// <summary>نسبة fIPAR التي تُعتبَر عندها التغطية 70-75% - عتبة بلوغ Kc الذروة</summary>
    public double CanopyCoverMidThreshold { get; set; } = 0.70;

    /// <summary>كفاءة تطبيق نظام الري (تنقيط = 90% في تجربة Ghota 82 المرجعية)</summary>
    public double IrrigationEfficiency { get; set; } = 0.90;

    /// <summary>
    /// نسبة الاستنفاذ المسموح بها من الماء الكلي المتاح (Management Allowed
    /// Depletion - MAD) = نسبة من (السعة الحقلية − نقطة الذبول الدائم)، التي عندها
    /// **يبدأ الإجهاد المائي فعليًا** (Ks بصيغة FAO-56 ذات المرحلتين: معدوم قبلها،
    /// خطي بعدها حتى الذبول). هذه **خاصية فسيولوجية للمحصول** (حوالي 45-50% للذرة
    /// وفق FAO-56)، لا قرارًا إداريًا - تُستخدَم دائمًا في حساب الإجهاد بغض النظر
    /// عن استراتيجية الري المختارة.
    /// </summary>
    public double AllowableDepletionFraction { get; set; } = 0.45;

    /// <summary>
    /// نسبة MAD المُستخدَمة في حساب RAW لجدولة الري التلقائي في سيناريو "بلا إجهاد"
    /// (قرار إداري يتحكم به شريط الواجهة) - **منفصلة تصميميًا** عن AllowableDepletionFraction
    /// الفسيولوجية أعلاه (التي تحكم فعليًا متى يبدأ الإجهاد الحقيقي في موازنة المياه)،
    /// وإن كانت القيمتان تُضبَطان عادة على نفس الرقم عمليًا (0.45 للذرة) لضمان جدولة
    /// واقعية لا مفرطة الحذر ولا متأخرة.
    /// </summary>
    public double AutoIrrigationTriggerFraction { get; set; } = 0.45;

    /// <summary>
    /// ✅ أُعيد تفعيلها بمفهوم مختلف ومُتحقَّق منه رياضيًا: عمق "المنطقة الجذرية
    /// الإدارية الفعّالة" (سم) - يُستخدَم **فقط** في حساب RAW لجدولة الري
    /// التلقائي، منفصل عمدًا عن عمق الجذر الديناميكي الكامل المستخدَم في موازنة
    /// المياه الفعلية. اكتُشفت الحاجة إليه من ملاحظة الباحث: فاصل الري الحقيقي في
    /// حمص (~5-6 أيام عند MAD=50%) لا يطابق الفاصل المحسوب من العمق الكامل
    /// (يصل 11+ يومًا لاحقًا في الموسم) - لأن معظم الامتصاص الفعلي يتركّز في
    /// الطبقات العليا بصرف النظر عن العمق الكلي للجذر. القيمة الافتراضية (70سم)
    /// مُتحقَّق منها رياضيًا: تُعيد إنتاج فاصل ~5.4 يوم بدقة، مطابقًا للواقع الحقلي.
    /// </summary>
    public double ManagementRootDepthCapCm { get; set; } = 70.0;

    public CropParameters Clone()
    {
        var clone = (CropParameters)MemberwiseClone();
        clone.ThermalRequirements = new Dictionary<GrowthStage, double>(ThermalRequirements);
        return clone;
    }
}
