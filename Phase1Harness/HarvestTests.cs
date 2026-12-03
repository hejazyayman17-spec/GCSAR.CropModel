using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.Sandbox;

namespace Harness;

/// <summary>
/// اختبارات قاعدة الحصاد الملزم والحصاد المبكر (قرار الباحث 2026-10-17، الخيار ب):
///   قبل الإزهار → لا غلة | بين الإزهار والنضج → تتناسب مع امتلاء الحبوب | بعد النضج → بلا تغيير.
/// تُشغَّل: dotnet run -c Release -- harvest-tests
/// </summary>
public static class HarvestTests
{
    static int _pass, _fail;

    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) { _pass++; Console.WriteLine("PASS  " + name); }
        else { _fail++; Console.WriteLine("FAIL  " + name + (detail.Length > 0 ? "  -> " + detail : "")); }
    }

    public static int Run(string weatherCsv)
    {
        _pass = 0; _fail = 0;
        var weather = GoldenMaster.LoadWeather(weatherCsv);
        var crop = SampleData.BuildDurumWheatCropParameters();
        var (sow, baseEvents) = GoldenMaster.StandardManagement(crop, false);
        DateTime lastWeather = weather.Max(w => w.Date);

        SimulationResult Sim(DateTime? harvest, bool stopAuto = true)
        {
            var ev = new List<ManagementEvent>(baseEvents);
            if (harvest.HasValue)
                ev.Add(new ManagementEvent { Date = harvest.Value, Type = ManagementEventType.Harvest });
            return new SimulationEngine().RunSimulation(
                crop.Clone(), GoldenMaster.StandardSoil(), weather, ev, GoldenMaster.StandardSite(), sow,
                false, false, stopAuto);
        }

        // ----- مرجع: حصاد تلقائي عند الجهوزية -----
        var full = Sim(null);
        Check("المرجع: المحاكاة ناجحة", full.Success, full.ErrorMessage ?? "");
        if (!full.Success) { Console.WriteLine($"\nالنتيجة: {_pass} نجح، {_fail} فشل"); return 3; }

        Check("المرجع: مصدر الحصاد = إيقاف تلقائي عند الجهوزية", full.HarvestSource == HarvestSource.AutoAtReadiness, full.HarvestSource.ToString());
        Check("المرجع: لا حصاد مبكر وامتلاء الحبوب 1.0", !full.HarvestedBeforeMaturity && full.GrainFillProgressAtHarvest == 1.0);
        Check("المرجع: غلة موجبة", full.FinalYieldKgHa > 0, full.FinalYieldKgHa.ToString("F0"));

        DateTime flowerDay = full.DailyStates.First(d => d.Stage == GrowthStage.Flowering).Date.Date;
        DateTime matureDay = full.DailyStates.First(d => d.Stage == GrowthStage.Maturity).Date.Date;
        DateTime readyDay = full.HarvestDate!.Value.Date;
        Console.WriteLine($"      (إزهار {flowerDay:yyyy-MM-dd} | نضج {matureDay:yyyy-MM-dd} | جهوزية {readyDay:yyyy-MM-dd} | غلة المرجع {full.FinalYieldKgHa:F0})");

        // ----- حصاد قبل الإزهار → لا غلة -----
        var early = Sim(sow.AddDays(45));
        Check("حصاد قبل الإزهار: ناجحة", early.Success, early.ErrorMessage ?? "");
        Check("حصاد قبل الإزهار: الغلة صفر", early.FinalYieldKgHa == 0.0, early.FinalYieldKgHa.ToString("F2"));
        Check("حصاد قبل الإزهار: حصاد مبكر ومصدر صريح", early.HarvestedBeforeMaturity && early.HarvestSource == HarvestSource.Explicit);
        Check("حصاد قبل الإزهار: تنبيه ظاهر", early.Warnings.Count > 0);
        Check("حصاد قبل الإزهار: الكتلة الحيوية لا تُصفَّر (الكتلة حقيقية)", early.FinalBiomassKgHa > 0);

        // ----- حصاد في منتصف امتلاء الحبوب → غلة جزئية -----
        DateTime mid = flowerDay.AddDays((matureDay - flowerDay).Days / 2);
        var partial = Sim(mid);
        Check("حصاد منتصف الامتلاء: امتلاء بين 0 و1", partial.GrainFillProgressAtHarvest > 0.0 && partial.GrainFillProgressAtHarvest < 1.0,
            partial.GrainFillProgressAtHarvest.ToString("F3"));
        Check("حصاد منتصف الامتلاء: الغلة بين 0 والمرجع", partial.FinalYieldKgHa > 0.0 && partial.FinalYieldKgHa < full.FinalYieldKgHa,
            $"{partial.FinalYieldKgHa:F0} مقابل {full.FinalYieldKgHa:F0}");
        Check("حصاد منتصف الامتلاء: تنبيه ظاهر", partial.Warnings.Count > 0 && partial.HarvestedBeforeMaturity);

        // ----- رتابة: كلما تأخّر الحصاد (ضمن الإزهار→النضج) لا تنقص الغلة -----
        bool monotone = true; double prevYield = -1, prevProgress = -1; string where = "";
        int span = (matureDay - flowerDay).Days;
        for (int k = 0; k <= 6; k++)
        {
            var r = Sim(flowerDay.AddDays(span * k / 6));
            if (!r.Success || r.FinalYieldKgHa + 1e-9 < prevYield || r.GrainFillProgressAtHarvest + 1e-12 < prevProgress)
            { monotone = false; where = $"k={k}"; break; }
            prevYield = r.FinalYieldKgHa; prevProgress = r.GrainFillProgressAtHarvest;
        }
        Check("رتابة: الغلة وامتلاء الحبوب لا ينقصان بتأخير الحصاد", monotone, where);

        // ----- حصاد بعد النضج وقبل الجهوزية → مطابق للمرجع -----
        var afterMat = Sim(matureDay.AddDays(3));
        double tol = 1e-6 * Math.Max(1.0, full.FinalYieldKgHa);
        Check("حصاد بعد النضج: امتلاء 1.0 وبلا تنبيه حصاد مبكر", afterMat.GrainFillProgressAtHarvest == 1.0 && !afterMat.HarvestedBeforeMaturity);
        Check("حصاد بعد النضج: الغلة تطابق المرجع", Math.Abs(afterMat.FinalYieldKgHa - full.FinalYieldKgHa) <= tol,
            $"{afterMat.FinalYieldKgHa:F3} مقابل {full.FinalYieldKgHa:F3}");

        // ----- تأخّر الحصاد بعد الجهوزية → عقوبة 0.5%/يوم (سلوك قائم، لم يتغيّر) -----
        if (readyDay.AddDays(3) < lastWeather)
        {
            var late = Sim(readyDay.AddDays(3));
            double expectedRatio = 1.0 - 3 * crop.DailyYieldLossFractionIfHarvestDelayed;
            Check("تأخّر الحصاد 3 أيام: العقوبة 1.5%", Math.Abs(late.FinalYieldKgHa / full.FinalYieldKgHa - expectedRatio) < 1e-9,
                $"النسبة {late.FinalYieldKgHa / full.FinalYieldKgHa:F6} مقابل {expectedRatio:F6}");
            Check("تأخّر الحصاد: تنبيه ظاهر", late.Warnings.Any(w => w.Contains("تأخّر")));
        }
        else Console.WriteLine("      (تخطّي اختبار التأخير: بيانات الطقس لا تكفي)");

        // ----- حصاد صريح بعد آخر سجل طقس → ينتهي بنهاية البيانات مع تنبيه -----
        var beyond = Sim(lastWeather.AddDays(30));
        Check("حصاد بعد بيانات الطقس: ناجحة", beyond.Success, beyond.ErrorMessage ?? "");
        Check("حصاد بعد بيانات الطقس: المصدر = نهاية بيانات الطقس", beyond.HarvestSource == HarvestSource.EndOfWeatherData, beyond.HarvestSource.ToString());
        Check("حصاد بعد بيانات الطقس: تنبيه ظاهر", beyond.Warnings.Count > 0);

        // ----- بلا حصاد وبلا إيقاف تلقائي → نهاية بيانات الطقس مع تنبيه -----
        var noStop = Sim(null, stopAuto: false);
        Check("بلا حصاد وبلا إيقاف: المصدر = نهاية بيانات الطقس مع تنبيه", noStop.HarvestSource == HarvestSource.EndOfWeatherData && noStop.Warnings.Count > 0);

        // ----- تاريخ حصاد لا يلي البذار → رفض صريح -----
        var bad1 = Sim(sow.AddDays(-5));
        Check("حصاد قبل البذار: يُرفض برسالة", !bad1.Success && (bad1.ErrorMessage ?? "").Contains("تاريخ الحصاد"), bad1.ErrorMessage ?? "");
        var bad2 = Sim(sow);
        Check("حصاد يوم البذار نفسه: يُرفض", !bad2.Success);

        Console.WriteLine($"\nالنتيجة: {_pass} نجح، {_fail} فشل");
        return _fail == 0 ? 0 : 3;
    }
}
