using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Interfaces;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine.Helpers;
using GCSAR.CropModel.Engine.Modules;

namespace GCSAR.CropModel.Engine;

/// <summary>
/// التطبيق الفعلي الأول لـ ISimulationEngine - حلقة يومية بسيطة (طريقة أويلر الصريحة،
/// خطوة = يوم واحد) تربط الفينولوجيا وموازنتي الماء والأزوت والنمو معًا.
///
/// موازنة المياه أصبحت متعددة الطبقات ("الدلو المتدرّج") مع عمق جذر ديناميكي حقيقي
/// (راجع SOIL_WATER_DESIGN_PROPOSAL.md) - لا دلو واحد ثابت العمق منذ اليوم الأول كما
/// كان سابقًا. لا تزال أبسط من معادلة Richards التفاضلية الكاملة عمدًا، بطلب الباحث.
/// </summary>
public class SimulationEngine : ISimulationEngine
{
    private readonly IPhenologyModule _phenology;
    private readonly IWaterBalanceModule _water;
    private readonly INitrogenBalanceModule _nitrogen;
    private readonly IGrowthModule _growth;
    private readonly IReferenceEvapotranspirationModule _et0;
    private readonly IIrrigationScheduler _irrigationScheduler;
    private readonly INitrogenScheduler _nitrogenScheduler;
    private readonly IThermalStressModule _thermalStress;

    /// <summary>
    /// يقبل الوحدات الفرعية عبر الواجهات (Dependency Injection يدوي بسيط) -
    /// ما يسمح باستبدال أي وحدة دون تعديل هذه الحلقة.
    /// </summary>
    public SimulationEngine(
        IPhenologyModule? phenology = null,
        IWaterBalanceModule? water = null,
        INitrogenBalanceModule? nitrogen = null,
        IGrowthModule? growth = null,
        IReferenceEvapotranspirationModule? et0 = null,
        IIrrigationScheduler? irrigationScheduler = null,
        INitrogenScheduler? nitrogenScheduler = null,
        IThermalStressModule? thermalStress = null)
    {
        _phenology = phenology ?? new PhenologyModule();
        _water = water ?? new WaterBalanceModule();
        _nitrogen = nitrogen ?? new NitrogenBalanceModule();
        _growth = growth ?? new GrowthModule();
        _et0 = et0 ?? new PenmanMonteithModule();
        _irrigationScheduler = irrigationScheduler ?? new RawIrrigationScheduler();
        _nitrogenScheduler = nitrogenScheduler ?? new DemandBasedNitrogenScheduler();
        _thermalStress = thermalStress ?? new ThermalStressModule();
    }

    public SimulationResult RunSimulation(
        CropParameters cropParameters,
        SoilProfile soil,
        IReadOnlyList<WeatherRecord> weather,
        IReadOnlyList<ManagementEvent> management,
        SiteLocation site,
        DateTime sowingDate,
        bool useAutomaticNoStressIrrigation = false,
        bool useAutomaticNoStressNitrogen = false,
        bool stopAtMaturityIfNoHarvestEvent = true)
    {
        ArgumentNullException.ThrowIfNull(cropParameters);
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentNullException.ThrowIfNull(weather);
        ArgumentNullException.ThrowIfNull(management);
        ArgumentNullException.ThrowIfNull(site);

        try
        {
            var seasonWeather = weather
                .Where(w => w.Date >= sowingDate)
                .OrderBy(w => w.Date)
                .ToList();

            if (seasonWeather.Count == 0)
            {
                return new SimulationResult
                {
                    Success = false,
                    ErrorMessage = "لا توجد سجلات طقس بتاريخ لاحق أو مساوٍ لتاريخ البذار."
                };
            }

            if (soil.Layers.Count == 0)
            {
                return new SimulationResult { Success = false, ErrorMessage = "لا توجد طبقات تربة." };
            }

            // رطوبة كل طبقة مبدئيًا (مم) - يحل محل الدلو الواحد المُجمَّع السابق
            // ⚠️ إصلاح خلل حقيقي: لا تحقّق سابقًا من أن الرطوبة الابتدائية لا تتجاوز
            // السعة الحقلية - لو أُدخِلت قيمة أعلى بالخطأ، يبدأ النموذج بحالة مستحيلة
            // فيزيائيًا تبقى عالقة (Ks=1.0 دائمًا، لا إجهاد يظهر مهما حدث لاحقًا)
            var layerWaterMm = soil.Layers
                .Select(l => Math.Min(l.InitialWaterContent, l.FieldCapacity) * l.ThicknessCm * 10.0)
                .ToArray();
            double soilNitrateKgHa = soil.InitialNitrateKgHa();

            double cumulativeGdd = 0.0;
            double leafAreaIndex = 0.0;
            double biomassKgHa = 0.0;

            // ===== حالة التبريد الشتوي (Vernalization) =====
            // للذرة والمحاصيل الصيفية: VernalizationHoursRequired=0 → vernFactor=1 دائماً
            double cumulativeVernHours = 0.0;
            double vernFactor = cropParameters.VernalizationHoursRequired <= 0 ? 1.0 : 0.0;

            // ✅ حالة N بنموذج Soltani-Sinclair: ثلاثة أحواض منفصلة
            double leafNKgHa = 0.0;        // NLF: N في الأوراق
            double stemNKgHa = 0.0;        // NST: N في السيقان
            double grainNKgHa = 0.0;       // NGRN: N في الحبوب
            double cumulativeNUptake = 0.0;// CNUP: الامتصاص التراكمي
            double cumulativeMineralization = 0.0; // CNMIN للتتبع
            double previousMinLimitingStress = 1.0;
            double previousLeafAreaIndex = 0.0;
            // ملاحظة: cumulativeEtcSinceLastIrrigationMm أُزيل - المُجدوِل الجديد
            // يفحص الاستنفاذ الفعلي مباشرة، لا يتراكم ETc (راجع كتلة الري التلقائي)
            // ✅ إصلاح "البداية الباردة": المُجدوِل التلقائي كان ينتظر تراكم ETc من
            // الصفر قبل أول ري، ما سبَّب إجهادًا حقيقيًا في الأيام الأولى الحرجة
            // (اكتُشف من بيانات CSV حقيقية للباحث: SWDF=0.69 في اليوم الثالث، مع
            // أثر دائم على LAI لبقية الموسم بأكمله). الآن: ريّة تأسيسية فورية تملأ
            // منطقة الجذر الإدارية للسعة الحقلية بمجرد بدء الجدولة التلقائية.
            bool hasPrimedIrrigation = false;
            double transpirationPathBiomassKgHa = 0.0;
            double totalActualEtMm = 0.0;

            double floweringGdd = cropParameters.ThermalRequirements.TryGetValue(GrowthStage.Flowering, out var fg)
                ? fg : 700.0;
            double maturityGdd = cropParameters.ThermalRequirements.TryGetValue(GrowthStage.Maturity, out var mg)
                ? mg : 1400.0;

            var dailyStates = new List<DailyState>(seasonWeather.Count);
            var reproductiveStressFactors = new List<double>();
            double totalAutoAppliedNitrogenKgHa = 0.0;

            var explicitHarvestDates = management
                .Where(m => m.Type == ManagementEventType.Harvest)
                .Select(m => m.Date.Date)
                .ToHashSet();
            bool hasExplicitHarvestEvent = explicitHarvestDates.Count > 0;
            DateTime? explicitHarvestDate = hasExplicitHarvestEvent ? explicitHarvestDates.Min() : null;

            // ✅ خوارزمية "أيّهما يحدث أولاً" بطلب الباحث: النضج الفسيولوجي (تراكم
            // حراري) أو حدث حصاد صريح - مع تمييز واضح بين النضج الفسيولوجي
            // (توقّف التراكم الحيوي بيولوجيًا) وتاريخ "الجهوزية للحصاد" العملي
            // (يحتاج أيامًا إضافية للتجفيف الطبيعي، لا نموًا إضافيًا).
            DateTime? physiologicalMaturityDate = null;
            DateTime? harvestReadyDate = null;

            // ✅ الحصاد حدث ملزم يُنهي المحاكاة (قرار 2026-10-17): نتتبّع كيف انتهت المحاكاة فعلاً
            bool explicitHarvestReached = false;
            bool autoHarvestReached = false;

            // تاريخ حصاد لا يلي البذار خطأ إدخال - نرفضه صراحةً بدل أن يُتجاهَل بصمت
            if (explicitHarvestDate.HasValue && explicitHarvestDate.Value <= sowingDate.Date)
            {
                return new SimulationResult
                {
                    Success = false,
                    ErrorMessage = $"تاريخ الحصاد ({explicitHarvestDate.Value:yyyy-MM-dd}) لا يلي تاريخ البذار ({sowingDate.Date:yyyy-MM-dd})."
                };
            }

            foreach (var w in seasonWeather)
            {
                // الحصاد الصريح له الأولوية دائمًا إن حدث أولاً زمنيًا
                // (>= لا ==: يعمل حتى لو لم يكن يوم الحصاد نفسه موجودًا في سجلات الطقس)
                if (hasExplicitHarvestEvent && w.Date.Date >= explicitHarvestDate!.Value)
                {
                    explicitHarvestReached = true;
                    break;
                }

                // الإيقاف التلقائي عند "الجهوزية للحصاد" (لا النضج الفسيولوجي مباشرة)
                // - فقط إن لم يوجد حدث حصاد صريح وطُلِب هذا الخيار
                if (stopAtMaturityIfNoHarvestEvent && !hasExplicitHarvestEvent
                    && harvestReadyDate.HasValue && w.Date.Date >= harvestReadyDate.Value)
                {
                    autoHarvestReached = true;
                    break;
                }

                double irrigationToday = management
                    .Where(m => m.Type == ManagementEventType.Irrigation && m.Date.Date == w.Date.Date)
                    .Sum(m => m.AmountMm);

                double fertilizationToday = management
                    .Where(m => m.Type == ManagementEventType.Fertilization && m.Date.Date == w.Date.Date)
                    .Sum(m => m.AmountKgNHa);

                soilNitrateKgHa += fertilizationToday; // التسميد اليدوي فقط - التمعدن داخل NitrogenBalanceModule

                // ===== التبريد الشتوي (Vernalization) =====
                // Vernalization تمنع الإزهار لا الإنبات — البذرة تنبت بالحرارة فقط
                var (dailyVernHours, newVernCum, newVernFactor) =
                    VernalizationModule.Compute(w.MinTempC, w.MaxTempC, cumulativeVernHours, cropParameters);
                cumulativeVernHours = newVernCum;
                // نستخدم cumulativeGdd (أمس) لتحديد إن كنا قبل الإنبات أم بعده
                bool beforeEmergence = !cropParameters.ThermalRequirements.TryGetValue(
                    GrowthStage.Emergence, out double emergenceGdd)
                    || cumulativeGdd < emergenceGdd;
                vernFactor = beforeEmergence ? 1.0 : newVernFactor;

                var phenologyOut = _phenology.Advance(
                    cumulativeGdd, w.MaxTempC, w.MinTempC, cropParameters.BaseTemperatureC,
                    cropParameters.ThermalRequirements, cropParameters.UpperTemperatureCapC,
                    vernFactor);
                cumulativeGdd = phenologyOut.CumulativeGDD;

                if (!physiologicalMaturityDate.HasValue && cumulativeGdd >= maturityGdd)
                {
                    physiologicalMaturityDate = w.Date.Date;
                    harvestReadyDate = physiologicalMaturityDate.Value.AddDays(cropParameters.DaysToHarvestReadyAfterMaturity);
                }

                // عمق الجذر اليومي - نمو خطي بدلالة GDD حتى يكتمل عند الإزهار تقريبًا
                // (قرار مبسَّط بوعي بدل منحنى لوجستي إضافي يحتاج معايرة جديدة - راجع
                // SOIL_WATER_DESIGN_PROPOSAL.md). هذا يحل محل الافتراض القديم (عمق
                // ثابت = MaxRootDepthCm منذ اليوم الأول).
                double rootDepthCm = Math.Min(
                    cropParameters.MaxRootDepthCm,
                    cropParameters.MaxRootDepthCm * (cumulativeGdd / Math.Max(1.0, floweringGdd)));

                // ===== المرحلة ١: احسب GLAI المحتمل (بدون قيد N بعد) =====
                double potentialGlai = 0.0;
                if (phenologyOut.Stage is GrowthStage.Sowing or GrowthStage.Emergence or GrowthStage.Vegetative)
                {
                    if (leafAreaIndex <= 0.0 && phenologyOut.Stage != GrowthStage.Sowing)
                    {
                        leafAreaIndex = cropParameters.InitialLeafAreaIndexAtEmergence > 0.0
                            ? cropParameters.InitialLeafAreaIndexAtEmergence
                            : cropParameters.SeedlingBiomassKgHa * cropParameters.SpecificLeafArea / 10000.0;
                    }

                    double dailyGdd = Math.Max(0.0, (w.MaxTempC + w.MinTempC) / 2.0 - cropParameters.BaseTemperatureC);
                    double potentialLeafGrowth = cropParameters.RelativeLeafGrowthRate * dailyGdd
                        * leafAreaIndex * (1.0 - leafAreaIndex / cropParameters.MaxLeafAreaIndex);
                    potentialGlai = potentialLeafGrowth * previousMinLimitingStress;
                }

                // ✅ تقدير الإشعاع بـHargreaves-Samani (1985) إن كان مفقوداً من ملف الطقس
                // هذا يُوحِّد مصدر الإشعاع بين GrowthModule وPenmanMonteith
                double solarRadiation = w.SolarRadiationMJ;
                if (solarRadiation <= 0 || double.IsNaN(solarRadiation))
                {
                    int doy = w.Date.DayOfYear;
                    double latRad = site.LatitudeDegrees * Math.PI / 180.0;
                    double dr2 = 1.0 + 0.033 * Math.Cos(2.0 * Math.PI / 365.0 * doy);
                    double decl = 0.409 * Math.Sin(2.0 * Math.PI / 365.0 * doy - 1.39);
                    double sha = Math.Acos(Math.Clamp(-Math.Tan(latRad) * Math.Tan(decl), -1.0, 1.0));
                    double ra2 = (24.0 * 60.0 / Math.PI) * 0.0820 * dr2 *
                        (sha * Math.Sin(latRad) * Math.Sin(decl) + Math.Cos(latRad) * Math.Cos(decl) * Math.Sin(sha));
                    solarRadiation = 0.16 * Math.Sqrt(Math.Max(0.0, w.MaxTempC - w.MinTempC)) * ra2;
                }

                double fIparToday = 1.0 - Math.Exp(-cropParameters.ExtinctionCoefficient * leafAreaIndex);
                double referenceET0 = w.ReferenceET0Mm > 0.0 ? w.ReferenceET0Mm : _et0.Compute(w, site);
                double potentialTranspirationMm = fIparToday * referenceET0;

                if (useAutomaticNoStressIrrigation)
                {
                    // ⚠️ إصلاح خلل حقيقي أثبته الباحث تحليليًا: عمق القرار (التوقيت) وعمق
                    // الكمية (المروى فعليًا) كانا نفس العمق المحدود (ManagementRootDepthCapCm،
                    // ٧٠سم) - بينما حساب الإجهاد الفعلي (Ks) في WaterBalanceModule يستخدم
                    // العمق الديناميكي الكامل (rootDepthCm، يصل ١٥٠سم). النتيجة: عجز الطبقات
                    // العميقة (٧٠-١٥٠سم) لا يُروى أبدًا في "السيناريو الأمثل بلا إجهاد"، يتراكم
                    // بصمت، ويؤدي أحيانًا إلى Ks<1.0 حقيقي رغم تسمية السيناريو "بلا إجهاد" -
                    // ما يجعل غلة السيناريو الأمثل أحيانًا أقل من غلة تجربة حقلية رويت بعمق
                    // أكبر فعليًا. الإصلاح: عمق التوقيت يبقى ضحلًا (٧٠سم، مُتحقَّق منه رقميًا
                    // مقابل فاصل الري الحقيقي ~٥.٤ يوم)، لكن عمق حساب الكمية يصبح العمق
                    // الديناميكي الكامل نفسه المستخدَم في موازنة المياه - فتُصفَّر كل الطبقات
                    // النشطة إلى FC عند كل ريّة، ولا يتراكم عجز غير مرئي.
                    //
                    // إغلاق الموازنة هنا دقيق رياضيًا تحت افتراض تماثل معدل النضوب النسبي بين
                    // الطبقات (سحب تناسبي مع الماء المتاح، كما في WaterBalanceModule): يمكن
                    // إثبات أن نسبة (الماء المتاح فوق نقطة الذبول) بين أي طبقتين نشطتين تبقى
                    // ثابتة عبر الزمن تحت هذا القانون، وبما أن الري يعيد كل الطبقات لنفس النسبة
                    // الابتدائية (FC) عند كل حدث ري، فإن كسر النضوب الضحل يطابق كسر النضوب
                    // الكامل تمامًا بين ريّتين متتاليتين. الانحرافان الوحيدان عن هذا (تبخر
                    // السطح المستقل، ودخول طبقات جديدة عند FC مع نمو الجذر) يدفعان كلاهما نحو
                    // إطلاق الري مبكرًا لا متأخرًا - أي حيطة زائدة آمنة، لا نقصًا.
                    double schedulingRootDepthCm = Math.Min(rootDepthCm, cropParameters.ManagementRootDepthCapCm);
                    var (schedulingFc, schedulingWp) = ComputeRootZoneCapacities(soil.Layers, schedulingRootDepthCm);
                    double schedulingCurrentWaterMm = ComputeRootZoneCurrentWaterMm(soil.Layers, layerWaterMm, schedulingRootDepthCm);

                    double schedulingTotalAvailableMm = Math.Max(1e-6, schedulingFc - schedulingWp);
                    double schedulingDepletionMm = Math.Max(0.0, schedulingFc - schedulingCurrentWaterMm);
                    double schedulingDepletionFraction = schedulingDepletionMm / schedulingTotalAvailableMm;

                    if (!hasPrimedIrrigation || schedulingDepletionFraction >= cropParameters.AutoIrrigationTriggerFraction)
                    {
                        // الكمية تُحسَب من عجز المنطقة الجذرية الديناميكية الكاملة (لا الضحلة
                        // فقط) - يُعيد الرطوبة للسعة الحقلية بالكامل على كامل عمق الجذر الفعلي
                        var (fullRootZoneFc, _) = ComputeRootZoneCapacities(soil.Layers, rootDepthCm);
                        double fullRootZoneCurrentWaterMm = ComputeRootZoneCurrentWaterMm(soil.Layers, layerWaterMm, rootDepthCm);
                        double fullRootZoneDepletionMm = Math.Max(0.0, fullRootZoneFc - fullRootZoneCurrentWaterMm);

                        irrigationToday = fullRootZoneDepletionMm / Math.Max(0.01, cropParameters.IrrigationEfficiency);
                        hasPrimedIrrigation = true;
                    }
                    else
                    {
                        irrigationToday = 0.0;
                    }
                }

                // ✅ تبخر مباشر من التربة العارية - (1−fIPAR)×ET0، يسدّ الفجوة التي
                // اكتشفها الباحث رياضيًا (تراكم fIPAR×ET0 وحدها لا يطابق فاصل الري
                // الحقيقي 5-6 أيام - فجوة ~25-30% تحقَّقت رقميًا). لا يدخل حساب النمو.
                double potentialSoilEvaporationMm = (1.0 - fIparToday) * referenceET0;

                var waterOut = _water.Compute(
                    potentialTranspirationMm, potentialSoilEvaporationMm, soil.Layers, layerWaterMm, rootDepthCm,
                    w.PrecipitationMm, irrigationToday, cropParameters.AllowableDepletionFraction);
                layerWaterMm = waterOut.LayerWaterContentMm;

                // ✅ نحسب حركة الكتلة الحيوية المبدئية (بدون إجهاد أزوتي بعد) لتزويد
                // نموذج الأزوت بـGLAI وGST وSGR - ثم نعيد الحساب بالإجهاد الفعلي
                double prelimStress = waterOut.WaterStressFactor
                    * _thermalStress.Compute(w.MaxTempC, w.MinTempC, cropParameters.BaseTemperatureC,
                        cropParameters.OptimalTempLowC, cropParameters.OptimalTempHighC,
                        cropParameters.MaxTempThresholdC);
                var prelimGrowth = _growth.ComputeDailyGrowth(
                    leafAreaIndex, cropParameters.ExtinctionCoefficient, cropParameters.RadiationUseEfficiency,
                    solarRadiation, waterOut.ActualTranspirationMm, cropParameters.NormalizedTranspirationEfficiency,
                    w.VaporPressureDeficitKPa, prelimStress,
                    nitrogenAndThermalStressFactor: prelimStress); // prelimStress قبل N — تقدير مؤقت

                // ✅ إصلاح #2: Flowering (R1/VT) هو بداية امتلاء الحبوب فعلياً
                // Soltani-Sinclair: isSeedGrowthStage يبدأ من Flowering، لا GrainFilling
                // ✅ إصلاح #5: نسبة الساق ديناميكية بدل 45% ثابتة
                // Soltani-Sinclair: في الطور الخضري الساق تأخذ نصف الكتلة (~50%)
                // في الإزهار وما بعده تنتقل الكتلة للحبة → نسبة الساق تنخفض
                double stemFraction = phenologyOut.Stage switch
                {
                    GrowthStage.Sowing or GrowthStage.Emergence or GrowthStage.Vegetative => 0.50,
                    GrowthStage.Flowering => 0.35,
                    GrowthStage.GrainFilling => 0.20,
                    _ => 0.10
                };

                // ✅ إصلاح #2: Flowering هو بداية امتلاء الحبوب فعلياً (Soltani-Sinclair)
                bool isSeedStage = phenologyOut.Stage is GrowthStage.Flowering
                    or GrowthStage.GrainFilling or GrowthStage.Maturity;
                double meanTemp = (w.MaxTempC + w.MinTempC) / 2.0;
                // ✅ إصلاح #4: FTSW للتمعدن من الطبقة السطحية (0-30 سم) فقط
                // Soltani-Sinclair: التمعدن نشاط ميكروبي سطحي — FTSW من منطقة الجذر
                // الكاملة يُبالغ في الرطوبة المتاحة للتمعدن خاصةً عند عمق جذر 60-150 سم
                double topLayerFtsw;
                if (waterOut.LayerWaterContentMm.Length > 0 && soil.Layers.Count > 0)
                {
                    double topFC = soil.Layers[0].FieldCapacity * soil.Layers[0].ThicknessCm * 10.0;
                    double topWP = soil.Layers[0].WiltingPoint * soil.Layers[0].ThicknessCm * 10.0;
                    double topW  = waterOut.LayerWaterContentMm[0];
                    topLayerFtsw = topFC > topWP
                        ? Math.Clamp((topW - topWP) / (topFC - topWP), 0.0, 1.0)
                        : 0.0;
                }
                else
                {
                    // احتياطي: استخدم منطقة الجذر الكاملة
                    topLayerFtsw = waterOut.RootZoneWaterContentMm > 1e-6
                        ? Math.Clamp((waterOut.RootZoneWaterContentMm - waterOut.RootZoneWiltingPointMm)
                            / (waterOut.RootZoneFieldCapacityMm - waterOut.RootZoneWiltingPointMm), 0.0, 1.0)
                        : 0.0;
                }

                // ✅ الطلب اليومي مرتبط بـGDD_Flowering — الدليل الورقي يبلغ ذروته عند الإزهار
                // GLAI_مستهدف = MaxLAI × GDD_اليوم / GDD_Flowering
                // يُعطي نقطة تشبّع ~١٢٠-١٥٠ كغ N/هـ (الاحتياج الكلي للذرة بما يشمل الساق والحبوب)
                // floweringGdd مُعرَّفة في السطر 122 خارج الحلقة — نستخدمها مباشرة
                // ✅ إصلاح #3: طلب N يستخدم GDD المُسقَّف (نفس الفينولوجيا)
                // الفينولوجيا: effectiveTmax = min(Tmax, UpperTempCap)
                // طلب N يجب أن يكون متسقاً — بدونه نقطة التشبّع الأزوتي تتحول عن الإزهار
                double effectiveTmaxForN = Math.Min(w.MaxTempC, cropParameters.UpperTemperatureCapC);
                double dailyGddToday = Math.Max(0.0, (effectiveTmaxForN + w.MinTempC) / 2.0 - cropParameters.BaseTemperatureC);

                double minDailyGlaiDemand;
                if (phenologyOut.Stage is GrowthStage.Sowing or GrowthStage.Emergence or GrowthStage.Vegetative)
                {
                    // الطلب اليومي للأوراق = MaxLAI × GDD_اليوم / GDD_Flowering
                    // موزَّع على فترة النمو الخضري كاملة بشكل متناسب مع التراكم الحراري
                    double targetGlaiPerGdd = cropParameters.MaxLeafAreaIndex / Math.Max(1.0, floweringGdd);
                    double targetDailyGlai = targetGlaiPerGdd * dailyGddToday;
                    minDailyGlaiDemand = Math.Max(potentialGlai, targetDailyGlai);
                }
                else
                {
                    minDailyGlaiDemand = potentialGlai;
                }

                var nitrogenOut = _nitrogen.Compute(
                    leafNKgHa, stemNKgHa, grainNKgHa,
                    soilNitrateKgHa,
                    leafAreaIndex,
                    minDailyGlaiDemand,
                    prelimGrowth.DailyBiomassIncrementKgHa * stemFraction,
                    prelimGrowth.DailyBiomassIncrementKgHa * cropParameters.HarvestIndexPotential,
                    prelimGrowth.DailyBiomassIncrementKgHa,
                    isSeedStage, meanTemp, topLayerFtsw,
                    biomassKgHa * (1.0 - cropParameters.HarvestIndexPotential),
                    cropParameters.NitrogenParams, soil);

                double totalFertilizationAppliedToday = fertilizationToday;

                if (useAutomaticNoStressNitrogen && nitrogenOut.NitrogenStressFactor < 1.0)
                {
                    // ⚠️ إصلاح خلل حقيقي أثبته الباحث تحليليًا (بنفس بصمة خلل عمق الجذر
                    // في الري): كانت هذه الكتلة تُعيد اشتقاق "الطلب" بصيغة أوراق+ساق
                    // فقط، بمعزل عن isSeedGrowthStage - فتُعطي ~صفر بعد الإزهار (حين
                    // يتوقف النمو الخضري)، بينما الطلب الحقيقي الذي يُقاس عليه
                    // NitrogenStressFactor يتحوّل بعد الإزهار لطلب الحبوب فقط
                    // (NitrogenBalanceModule.cs). النتيجة: التعزيز التلقائي كان يتوقف
                    // عن العمل تحديدًا في أهم مرحلة لتحديد الغلة (امتلاء الحبوب)، فيبقى
                    // إجهاد أزوتي حقيقي حتى في السيناريو المُسمّى "بلا إجهاد".
                    // الإصلاح: نقرأ nitrogenOut.DailyDemandKgHa مباشرة - نفس القيمة
                    // الداخلية التي يُقاس عليها الإجهاد، بدل تكرارها بصيغة قد تنحرف عنها.
                    double deficit = Math.Max(0.0, nitrogenOut.DailyDemandKgHa - nitrogenOut.ActualUptakeKgHa);
                    if (deficit > 0.01)
                    {
                        soilNitrateKgHa += deficit;
                        totalAutoAppliedNitrogenKgHa += deficit;
                        totalFertilizationAppliedToday += deficit;
                        nitrogenOut = _nitrogen.Compute(
                            leafNKgHa, stemNKgHa, grainNKgHa,
                            soilNitrateKgHa, // ✅ بلا إضافة مكررة
                            leafAreaIndex,
                            minDailyGlaiDemand,
                            prelimGrowth.DailyBiomassIncrementKgHa * stemFraction,
                            prelimGrowth.DailyBiomassIncrementKgHa * cropParameters.HarvestIndexPotential,
                            prelimGrowth.DailyBiomassIncrementKgHa,
                            isSeedStage, meanTemp, topLayerFtsw,
                            biomassKgHa * (1.0 - cropParameters.HarvestIndexPotential),
                            cropParameters.NitrogenParams, soil);
                    }
                }

                // تحديث أحواض N (Soltani-Sinclair Box 17.2)
                leafNKgHa = Math.Max(0.0, leafNKgHa + nitrogenOut.LeafNIncrementKgHa - nitrogenOut.LeafNRemovalKgHa);
                stemNKgHa = Math.Max(0.0, stemNKgHa + nitrogenOut.StemNIncrementKgHa - nitrogenOut.StemNRemovalKgHa);
                grainNKgHa += nitrogenOut.GrainNDemandKgHa;
                soilNitrateKgHa = nitrogenOut.SoilNitrateKgHa;
                cumulativeNUptake += nitrogenOut.ActualUptakeKgHa;
                cumulativeMineralization += nitrogenOut.CumulativeMineralizationKgHa;

                // ✅ CropLAIN مُبسَّط (Soltani-Sinclair 2012): تقييد نمو LAI بمعامل
                // إجهاد N — الطريقة الأكثر استقراراً التي تتجنب مشكلة الدائرة الحلقية
                // (LeafNIncrement يعتمد على LAI الذي يعتمد على LeafNIncrement).
                // المبدأ: عند نقص N، ينخفض LAI الفعلي بنسبة NitrogenStressFactor،
                // فينخفض fIPAR، فينخفض الإنتاج الحيوي والنتح معاً.
                if (potentialGlai > 0 && phenologyOut.Stage is not GrowthStage.Sowing)
                {
                    double nStress = nitrogenOut.NitrogenStressFactor;
                    double actualGlai = potentialGlai * nStress;
                    leafAreaIndex = Math.Min(cropParameters.MaxLeafAreaIndex, leafAreaIndex + actualGlai);
                    // إعادة حساب fIpar بعد تحديث LAI
                    fIparToday = 1.0 - Math.Exp(-cropParameters.ExtinctionCoefficient * leafAreaIndex);
                }

                double thermalStressFactor = _thermalStress.Compute(
                    w.MaxTempC, w.MinTempC, cropParameters.BaseTemperatureC,
                    cropParameters.OptimalTempLowC, cropParameters.OptimalTempHighC,
                    cropParameters.MaxTempThresholdC);

                // ✅ إصلاح #1: فصل إجهاد N+حرارة عن إجهاد الماء لمسار النتح
                // minLimitingStress = ماء × N × حرارة → للمسار الإشعاعي (صحيح)
                // nitrogenAndThermalOnly = N × حرارة → للمسار النتحي (actualT يحمل الماء بالفعل)
                double minLimitingStress = waterOut.WaterStressFactor
                    * nitrogenOut.NitrogenStressFactor
                    * thermalStressFactor;

                double nitrogenAndThermalOnly = nitrogenOut.NitrogenStressFactor * thermalStressFactor;

                var growthOut = _growth.ComputeDailyGrowth(
                    leafAreaIndex, cropParameters.ExtinctionCoefficient, cropParameters.RadiationUseEfficiency,
                    solarRadiation, waterOut.ActualTranspirationMm, cropParameters.NormalizedTranspirationEfficiency,
                    w.VaporPressureDeficitKPa, minLimitingStress,
                    nitrogenAndThermalStressFactor: nitrogenAndThermalOnly);

                // ✅ التراكم الحيوي يتوقف عند النضج الفسيولوجي - لا نمو وهمي بعده
                // (كان هذا غائبًا سابقًا، يسبِّب مبالغة حقيقية في الغلة الكامنة)
                if (!physiologicalMaturityDate.HasValue)
                    biomassKgHa += growthOut.DailyBiomassIncrementKgHa;
                transpirationPathBiomassKgHa += growthOut.TranspirationPathBiomassKgHa;
                totalActualEtMm += waterOut.ActualTranspirationMm + waterOut.ActualSoilEvaporationMm;
                previousMinLimitingStress = minLimitingStress;
                previousLeafAreaIndex = leafAreaIndex;

                if (phenologyOut.Stage is GrowthStage.Flowering or GrowthStage.GrainFilling)
                    reproductiveStressFactors.Add(minLimitingStress);

                dailyStates.Add(new DailyState
                {
                    Date = w.Date,
                    Stage = phenologyOut.Stage,
                    CumulativeGDD = cumulativeGdd,
                    LeafAreaIndex = leafAreaIndex,
                    AbovegroundBiomassKgHa = biomassKgHa,
                    RootDepthCm = rootDepthCm, // ✅ ديناميكي حقيقي الآن، لا ثابتًا منذ اليوم الأول
                    SoilWaterContentMm = layerWaterMm.Sum(), // مجموع كل الطبقات (للتقارير العامة فقط)
                    SoilNitrateKgHa = soilNitrateKgHa,
                    PotentialTranspirationMm = potentialTranspirationMm,
                    ActualTranspirationMm = waterOut.ActualTranspirationMm,
                    SoilEvaporationMm = waterOut.ActualSoilEvaporationMm,
                    MaxTempC = w.MaxTempC,
                    MinTempC = w.MinTempC,
                    ReferenceET0Mm = referenceET0,
                    IrrigationAppliedMm = irrigationToday,
                    FertilizationAppliedKgNHa = totalFertilizationAppliedToday,
                    WaterStressFactor = waterOut.WaterStressFactor,
                    NitrogenStressFactor = nitrogenOut.NitrogenStressFactor,
                    ThermalStressFactor = thermalStressFactor
                });
            }

            double avgReproductiveStress = reproductiveStressFactors.Count > 0
                ? reproductiveStressFactors.Average()
                : 1.0;

            double harvestIndex = cropParameters.HarvestIndexPotential
                - cropParameters.HarvestIndexStressSensitivity * (1.0 - avgReproductiveStress);
            harvestIndex = Math.Clamp(harvestIndex, 0.0, cropParameters.HarvestIndexPotential);

            // ===== قاعدة الحصاد المبكر (قرار الباحث 2026-10-17، الخيار ب) =====
            // الحبوب لا تتكوّن قبل الإزهار، وبعده يمتلئ الحب تدريجيًا حتى النضج الفسيولوجي.
            // لذلك عند الحصاد قبل النضج:
            //   - قبل الإزهار (GDD ≤ عتبة الإزهار)  → لا غلة (التقدّم = 0)
            //   - بين الإزهار والنضج               → الغلة تتناسب مع تقدّم امتلاء الحبوب
            //     p = (GDD_الحصاد − GDD_الإزهار) / (GDD_النضج − GDD_الإزهار)  (زمن حراري خطي)
            //   - عند النضج أو بعده                 → p = 1 (لا تغيير إطلاقًا عن السلوك السابق)
            // تبسيط واعٍ: امتلاء الحبوب خطي في الزمن الحراري، وكتلة الحصاد هي الكتلة المتراكمة
            // فعلاً حتى ذلك اليوم. لا تُعايَر هذه القاعدة (لا معامل حر) - تنتج عن عتبتَي الإزهار والنضج.
            // الأصناف العلفية/الحلوة تُعرَّف عتبة "النضج" فيها عند مرحلة حصادها المقصودة، فيكون p=1 عندها.
            double grainFillProgress;
            if (physiologicalMaturityDate.HasValue || cumulativeGdd >= maturityGdd)
                grainFillProgress = 1.0;
            else if (cumulativeGdd <= floweringGdd)
                grainFillProgress = 0.0;
            else
                grainFillProgress = Math.Clamp(
                    (cumulativeGdd - floweringGdd) / Math.Max(1.0, maturityGdd - floweringGdd), 0.0, 1.0);

            // × 1.0 دقيق ثنائيًا: الحالات الناضجة تبقى مطابقة حرفيًا لما قبل القاعدة
            double finalYieldKgHa = biomassKgHa * harvestIndex * grainFillProgress;

            var warnings = new List<string>();
            DateTime lastSimulatedDate = dailyStates.Count > 0 ? dailyStates[dailyStates.Count - 1].Date.Date : sowingDate.Date;

            HarvestSource harvestSource;
            DateTime harvestDate;
            if (explicitHarvestReached)
            {
                harvestSource = HarvestSource.Explicit;
                harvestDate = explicitHarvestDate!.Value;
            }
            else if (autoHarvestReached)
            {
                harvestSource = HarvestSource.AutoAtReadiness;
                harvestDate = harvestReadyDate!.Value;
            }
            else
            {
                // لم يقع حصاد صريح ولا إيقاف تلقائي: انتهت المحاكاة بانتهاء بيانات الطقس.
                // نُعامِل آخر يوم كيوم حصاد (الحصاد ينهي المحاكاة دائمًا) ونُنبِّه الباحث.
                harvestSource = HarvestSource.EndOfWeatherData;
                harvestDate = lastSimulatedDate;
                warnings.Add(hasExplicitHarvestEvent
                    ? $"حدث الحصاد ({explicitHarvestDate!.Value:yyyy-MM-dd}) يقع بعد آخر سجل طقس ({lastSimulatedDate:yyyy-MM-dd}); عُدّ الحصاد عند نهاية بيانات الطقس."
                    : $"لم يُحدَّد حصاد ولم تُوقَف المحاكاة عند الجهوزية للحصاد; عُدّ الحصاد عند نهاية بيانات الطقس ({lastSimulatedDate:yyyy-MM-dd}).");
            }

            bool harvestedBeforeMaturity = grainFillProgress < 1.0;
            if (harvestedBeforeMaturity)
            {
                warnings.Add(grainFillProgress <= 0.0
                    ? "حصاد قبل الإزهار: لا غلة حبوب (الحبوب لم تتكوّن بعد)."
                    : $"حصاد مبكر قبل النضج الفسيولوجي: بلغ امتلاء الحبوب {grainFillProgress:P0} فقط، فخُفِّضت الغلة بالنسبة نفسها.");
            }

            // ✅ عقوبة تأخّر الحصاد بطلب الباحث: إن تأخّر حدث الحصاد الصريح عن
            // تاريخ "الجهوزية للحصاد" (النضج الفسيولوجي + أيام التجفيف)، الغلة
            // لا تزيد بعدها - بل تتناقص تدريجيًا (فقد حقلي حقيقي: نهش طيور،
            // تفتّح قرون/سنابل، تعرّض جوي) - لا توقّفًا في النمو فقط.
            if (explicitHarvestDate.HasValue && harvestReadyDate.HasValue
                && explicitHarvestDate.Value > harvestReadyDate.Value)
            {
                int daysLate = (explicitHarvestDate.Value - harvestReadyDate.Value).Days;
                double lossFraction = Math.Clamp(daysLate * cropParameters.DailyYieldLossFractionIfHarvestDelayed, 0.0, 1.0);
                finalYieldKgHa *= (1.0 - lossFraction);
                if (lossFraction > 0.0)
                    warnings.Add($"تأخّر الحصاد {daysLate} يومًا عن الجهوزية: خُفِّضت الغلة {lossFraction:P1} (فقد حقلي).");
            }

            return new SimulationResult
            {
                DailyStates = dailyStates,
                FinalBiomassKgHa = biomassKgHa,
                FinalYieldKgHa = finalYieldKgHa,
                TotalAutoAppliedNitrogenKgHa = totalAutoAppliedNitrogenKgHa,
                TotalActualEvapotranspirationMm = totalActualEtMm,
                TotalTranspirationPathBiomassKgHa = transpirationPathBiomassKgHa,
                HarvestSource = harvestSource,
                HarvestDate = harvestDate,
                GrainFillProgressAtHarvest = grainFillProgress,
                HarvestedBeforeMaturity = harvestedBeforeMaturity,
                Warnings = warnings,
                Success = true
            };
        }
        catch (Exception ex)
        {
            return new SimulationResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    /// <summary>
    /// يحسب السعة الحقلية ونقطة الذبول الدائم "لمنطقة الجذر الفعّالة" عند عمق مُعطى -
    /// نفس منطق التجميع المستخدَم داخل WaterBalanceModule، مُستخرَج هنا لتفادي مشكلة
    /// "البيضة والدجاجة" (جدولة الري تحتاج هذا الرقم قبل استدعاء موازنة المياه لهذا اليوم).
    /// </summary>
    private static (double FcMm, double WpMm) ComputeRootZoneCapacities(IReadOnlyList<SoilLayer> layers, double rootDepthCm)
    {
        double cumulativeDepth = 0.0;
        double fcMm = 0.0, wpMm = 0.0;
        foreach (var layer in layers)
        {
            double layerTop = cumulativeDepth;
            double layerBottom = cumulativeDepth + layer.ThicknessCm;
            cumulativeDepth = layerBottom;

            double fraction = rootDepthCm <= layerTop ? 0.0
                : rootDepthCm >= layerBottom ? 1.0
                : (rootDepthCm - layerTop) / layer.ThicknessCm;

            fcMm += layer.FieldCapacity * layer.ThicknessCm * 10.0 * fraction;
            wpMm += layer.WiltingPoint * layer.ThicknessCm * 10.0 * fraction;
        }
        return (fcMm, wpMm);
    }

    /// <summary>
    /// الرطوبة الفعلية الحالية (لا السعات النظرية) في منطقة الجذر عند عمق مُعطى -
    /// ✅ أُضيفت لإصلاح خلل حقيقي: الريّة التأسيسية كانت تفترض عجزًا ثابتًا
    /// (FC−WP) بصرف النظر عن الرطوبة الابتدائية الفعلية المُدخَلة في تبويب
    /// التربة - إن كانت أقل من FC−WP فعليًا، الريّة التأسيسية لم تكن كافية.
    /// </summary>
    private static double ComputeRootZoneCurrentWaterMm(IReadOnlyList<SoilLayer> layers, double[] currentWaterMm, double rootDepthCm)
    {
        double cumulativeDepth = 0.0;
        double waterMm = 0.0;
        for (int i = 0; i < layers.Count; i++)
        {
            double layerTop = cumulativeDepth;
            double layerBottom = cumulativeDepth + layers[i].ThicknessCm;
            cumulativeDepth = layerBottom;

            double fraction = rootDepthCm <= layerTop ? 0.0
                : rootDepthCm >= layerBottom ? 1.0
                : (rootDepthCm - layerTop) / layers[i].ThicknessCm;

            waterMm += currentWaterMm[i] * fraction;
        }
        return waterMm;
    }
    // ✅ إصلاح #6: حُذف ComputeKc (رمز ميت) — لم يُستدعَ قط في الحلقة الرئيسية.
    // Kc يُستخدَم في جدولة الري الحقلية (FAO-56) لكنه غير ضروري في
    // نموذج Soltani-Sinclair الذي يعتمد على fIPAR مباشرةً.
}
