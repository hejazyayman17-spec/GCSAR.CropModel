using System.Globalization;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.UI.IO;

/// <summary>
/// استيراد طقس من ملف CSV - بلا أي اعتمادية خارجية (لا حزمة NuGet لقراءة اكسل).
/// يمكنك تصدير أي ملف اكسل إلى CSV (File > Save As > CSV) قبل الاستيراد.
///
/// الأعمدة المطلوبة (بأي ترتيب): Date, MaxTempC, MinTempC
/// الإشعاع SolarRadiationMJ: إن غاب لأي يوم، يقدّره المحرك بمعادلة Hargreaves-Samani (تحذير).
/// الاختيارية: PrecipitationMm (0)، WindSpeedMs (2.0)، VPD_kPa، أو RHMaxPct/RHMinPct لاشتقاق VPD.
///
/// ✅ مراجعة 2026-10: بوابة جودة بيانات - الملف الذي لا يجتاز الفحص يُرفض برسالة
/// عربية محددة بدل أن يُنتج نتائج خاطئة بصمت:
///  - فاصل الحقول يُكتشف تلقائياً (, أو ; أو Tab) - اكسل العربي يصدّر غالباً بـ ;
///    ويُقبل الفاصل العشري "," عند استخدام ; كفاصل.
///  - التاريخ: الصيغة yyyy-MM-dd هي الموصى بها. للصيغ ذات الشرطة المائلة يُحسَم الالتباس
///    يوم/شهر مقابل شهر/يوم بأيّهما يعطي تسلسلاً يومياً متصلاً؛ وعند التعادل يُفترض
///    يوم/شهر/سنة مع تحذير (سابقاً: كان يُقرأ شهر/يوم دائماً بصمت).
///  - رفض: حرارة مفقودة، Tmax أقل من Tmin، قيم مستحيلة، إشعاع خارج النطاق (وحدة خاطئة)،
///    مطر سالب، تواريخ مكررة، وفجوات أيام (المحرك يعامل السجلات كأيام متتالية).
///  - تحذيرات تُتاح في LastWarnings: إشعاع مفقود، VPD افتراضي.
/// </summary>
public static class WeatherCsvImporter
{
    /// <summary>تحذيرات آخر استيراد ناجح (لا تمنع التشغيل لكن تؤثر على الدقة).</summary>
    public static IReadOnlyList<string> LastWarnings { get; private set; } = Array.Empty<string>();

    private static readonly string[] IsoFormats =
        { "yyyy-MM-dd", "yyyy-M-d", "yyyy/MM/dd", "yyyy/M/d" };
    private static readonly string[] DayFirstFormats =
        { "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "d.M.yyyy" };
    private static readonly string[] MonthFirstFormats =
        { "M/d/yyyy", "MM/dd/yyyy", "M-d-yyyy", "MM-dd-yyyy" };

    public static List<WeatherRecord> Import(string filePath)
    {
        var warnings = new List<string>();
        LastWarnings = warnings;

        var lines = File.ReadAllLines(filePath);
        if (lines.Length < 2)
            throw new InvalidOperationException("الملف لا يحتوي بيانات كافية (يحتاج سطر عناوين وسطر بيانات واحد على الأقل)");

        string header = lines[0].TrimStart('﻿');
        char sep = DetectSeparator(header);

        var headers = header.Split(sep).Select(h => h.Trim().Trim('"')).ToArray();
        int IndexOf(string name) => Array.FindIndex(headers, h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase));

        int dateIdx = IndexOf("Date");
        int maxTIdx = IndexOf("MaxTempC");
        int minTIdx = IndexOf("MinTempC");
        int solarIdx = IndexOf("SolarRadiationMJ");
        int precipIdx = IndexOf("PrecipitationMm");
        int vpdIdx = IndexOf("VPD_kPa");
        int rhMaxIdx = IndexOf("RHMaxPct");
        int rhMinIdx = IndexOf("RHMinPct");
        int windIdx = IndexOf("WindSpeedMs");

        if (dateIdx < 0 || maxTIdx < 0 || minTIdx < 0)
            throw new InvalidOperationException(
                "أعمدة مطلوبة مفقودة في سطر العناوين. الحد الأدنى: Date, MaxTempC, MinTempC "
                + "(تأكد من الفاصل بين الأعمدة وأن أسماء الأعمدة بالإنجليزية كما هي بالضبط)");

        // جمع الصفوف غير الفارغة مع رقم سطرها الأصلي
        var rowCols = new List<string[]>();
        var rowLineNos = new List<int>();
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            rowCols.Add(lines[i].Split(sep).Select(c => c.Trim().Trim('"')).ToArray());
            rowLineNos.Add(i + 1);
        }
        if (rowCols.Count == 0)
            throw new InvalidOperationException("الملف لا يحتوي أي صف بيانات");

        // ===== التواريخ =====
        var rawDates = new List<string>(rowCols.Count);
        for (int r = 0; r < rowCols.Count; r++)
        {
            if (dateIdx >= rowCols[r].Length)
                throw new InvalidOperationException($"السطر {rowLineNos[r]}: عمود التاريخ غير موجود");
            rawDates.Add(rowCols[r][dateIdx]);
        }
        DateTime[] dates = ResolveDates(rawDates, rowLineNos, warnings);

        // ===== القيم والفحوص =====
        var errors = new List<string>();
        var records = new List<WeatherRecord>(rowCols.Count);
        int noSolarDays = 0, vpdFallbackDays = 0;

        for (int r = 0; r < rowCols.Count; r++)
        {
            var cols = rowCols[r];
            int ln = rowLineNos[r];

            double Num(int idx, double fallback)
            {
                if (idx < 0 || idx >= cols.Length) return fallback;
                return TryNum(cols[idx], sep, out var v) ? v : fallback;
            }

            double maxT = Num(maxTIdx, double.NaN);
            double minT = Num(minTIdx, double.NaN);
            double solar = Num(solarIdx, double.NaN);
            double precip = Num(precipIdx, 0.0);
            double wind = Num(windIdx, 2.0);

            if (double.IsNaN(maxT) || double.IsNaN(minT))
                errors.Add($"السطر {ln}: الحرارة العظمى أو الصغرى مفقودة أو غير رقمية");
            else
            {
                if (maxT < minT)
                    errors.Add($"السطر {ln}: الحرارة العظمى ({maxT}) أقل من الصغرى ({minT}) - هل العمودان مقلوبان؟");
                if (maxT > 60 || minT < -50)
                    errors.Add($"السطر {ln}: قيمة حرارة غير معقولة ({minT} / {maxT}) - هل هي قيمة مفقودة مثل -999؟");
            }

            if (double.IsNaN(solar) || solar <= 0)
                noSolarDays++;
            else if (solar > 45)
                errors.Add($"السطر {ln}: الإشعاع {solar} أكبر من الحد الفيزيائي (~40 ميغاجول/م²/يوم) - هل الوحدة واط/م² أو كالوري؟");

            if (precip < 0)
                errors.Add($"السطر {ln}: الهطول سالب ({precip})");
            if (wind < 0)
                errors.Add($"السطر {ln}: سرعة الرياح سالبة ({wind})");

            double vpd = ResolveVpd(cols, sep, vpdIdx, rhMaxIdx, rhMinIdx, maxT, minT, out bool vpdFallback);
            if (vpdFallback) vpdFallbackDays++;

            records.Add(new WeatherRecord
            {
                Date = dates[r],
                MaxTempC = maxT,
                MinTempC = minT,
                SolarRadiationMJ = solar,
                PrecipitationMm = precip,
                VaporPressureDeficitKPa = vpd,
                WindSpeedMs = wind
            });
        }

        // ===== التسلسل الزمني: تكرار وفجوات =====
        var sorted = records.OrderBy(x => x.Date).ToList();
        for (int i = 1; i < sorted.Count; i++)
        {
            int gap = (sorted[i].Date.Date - sorted[i - 1].Date.Date).Days;
            if (gap == 0)
                errors.Add($"التاريخ {sorted[i].Date:yyyy-MM-dd} مكرر");
            else if (gap > 1)
                errors.Add($"فجوة {gap - 1} يوم بعد {sorted[i - 1].Date:yyyy-MM-dd} (المحرك يعامل السجلات كأيام متتالية، فالفجوة تُفسد الحساب)");
        }

        if (errors.Count > 0)
        {
            const int maxShown = 6;
            string shown = string.Join(" | ", errors.Take(maxShown));
            string more = errors.Count > maxShown ? $" | ... و{errors.Count - maxShown} مشكلة أخرى" : "";
            throw new InvalidOperationException($"ملف الطقس غير صالح ({errors.Count} مشكلة): {shown}{more}");
        }

        if (noSolarDays > 0)
            warnings.Add($"{noSolarDays} يوم بلا إشعاع شمسي: سيُقدَّر بمعادلة Hargreaves-Samani (أقل دقة من القياس)");
        if (vpdFallbackDays > 0)
            warnings.Add($"{vpdFallbackDays} يوم بلا VPD ولا رطوبة نسبية: استُخدمت القيمة الافتراضية 1.0 كيلوباسكال (قد تُقلّل ET0 في المناخ الجاف)");

        return sorted;
    }

    private static char DetectSeparator(string header)
    {
        if (header.Contains(',')) return ',';
        if (header.Contains(';')) return ';';
        if (header.Contains('\t')) return '\t';
        return ',';
    }

    /// <summary>
    /// يقرأ رقماً بثقافة ثابتة. عند استخدام فاصل غير الفاصلة يُقبل "," كفاصل عشري.
    /// </summary>
    private static bool TryNum(string? s, char sep, out double value)
    {
        value = double.NaN;
        if (string.IsNullOrWhiteSpace(s)) return false;
        string t = s.Trim().Trim('"');
        if (sep != ',') t = t.Replace(',', '.');
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
        {
            value = v;
            return true;
        }
        return false;
    }

    private static string StripTime(string s)
    {
        string t = s.Trim();
        int cut = t.IndexOfAny(new[] { ' ', 'T' });
        return cut > 0 ? t.Substring(0, cut) : t;
    }

    private static bool TryDate(string text, string[] formats, out DateTime date) =>
        DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static DateTime[]? TryAll(string[] texts, string[] formats)
    {
        var result = new DateTime[texts.Length];
        for (int i = 0; i < texts.Length; i++)
            if (!TryDate(texts[i], formats, out result[i])) return null;
        return result;
    }

    private static int IrregularSteps(DateTime[] d)
    {
        int n = 0;
        for (int i = 1; i < d.Length; i++)
            if ((d[i] - d[i - 1]).Days != 1) n++;
        return n;
    }

    /// <summary>
    /// ISO (yyyy-MM-dd) يُعتمد مباشرة. غير ذلك: يُجرَّب يوم/شهر وشهر/يوم على الملف كله،
    /// ويُختار ما يعطي تسلسلاً يومياً متصلاً (أقل خطوات غير يومية). عند التعادل: يوم/شهر + تحذير.
    /// </summary>
    private static DateTime[] ResolveDates(List<string> raw, List<int> lineNos, List<string> warnings)
    {
        var texts = raw.Select(StripTime).ToArray();

        var iso = TryAll(texts, IsoFormats);
        if (iso != null) return iso;

        var dayFirst = TryAll(texts, DayFirstFormats);
        var monthFirst = TryAll(texts, MonthFirstFormats);

        if (dayFirst == null && monthFirst == null)
        {
            // أول سطر لا تنجح قراءته بأي صيغة
            for (int i = 0; i < texts.Length; i++)
            {
                if (!TryDate(texts[i], IsoFormats, out _)
                    && !TryDate(texts[i], DayFirstFormats, out _)
                    && !TryDate(texts[i], MonthFirstFormats, out _))
                    throw new InvalidOperationException(
                        $"تعذّر قراءة التاريخ في السطر {lineNos[i]}: '{raw[i]}'. الصيغة الموصى بها yyyy-MM-dd (مثال 2025-03-15)");
            }
            throw new InvalidOperationException("صيغ التاريخ في الملف غير متجانسة - وحّدها على yyyy-MM-dd");
        }

        if (dayFirst != null && monthFirst == null) return dayFirst;
        if (monthFirst != null && dayFirst == null)
        {
            warnings.Add("قُرئت التواريخ بصيغة شهر/يوم/سنة (لأنها الوحيدة المتسقة مع الملف)");
            return monthFirst;
        }

        int sd = IrregularSteps(dayFirst!);
        int sm = IrregularSteps(monthFirst!);
        if (sm < sd)
        {
            warnings.Add("قُرئت التواريخ بصيغة شهر/يوم/سنة (تعطي تسلسلاً يومياً متصلاً)");
            return monthFirst!;
        }
        if (sd < sm) return dayFirst!;

        warnings.Add("صيغة التاريخ ملتبسة (يوم/شهر أم شهر/يوم): افتُرض يوم/شهر/سنة. يُنصح بصيغة yyyy-MM-dd");
        return dayFirst!;
    }

    private static double ResolveVpd(string[] cols, char sep, int vpdIdx, int rhMaxIdx, int rhMinIdx,
        double maxT, double minT, out bool usedFallback)
    {
        usedFallback = false;

        // الأولوية: VPD مباشر إن وُجد
        if (vpdIdx >= 0 && vpdIdx < cols.Length && TryNum(cols[vpdIdx], sep, out double directVpd))
            return Math.Max(0.0, directVpd);

        // "خطة ب": اشتقاق من الرطوبة النسبية العظمى/الصغرى وفق FAO-56 (المعادلة 19)
        double rhMax = 0.0, rhMin = 0.0;
        bool hasRhMax = rhMaxIdx >= 0 && rhMaxIdx < cols.Length && TryNum(cols[rhMaxIdx], sep, out rhMax);
        bool hasRhMin = rhMinIdx >= 0 && rhMinIdx < cols.Length && TryNum(cols[rhMinIdx], sep, out rhMin);

        if (hasRhMax && hasRhMin && !double.IsNaN(maxT) && !double.IsNaN(minT))
        {
            double eTmax = SaturationVaporPressure(maxT);
            double eTmin = SaturationVaporPressure(minT);
            double es = (eTmax + eTmin) / 2.0;
            double ea = (eTmin * rhMax / 100.0 + eTmax * rhMin / 100.0) / 2.0;
            return Math.Max(0.0, es - ea);
        }

        // ملاذ أخير فقط - يُبلَّغ عنه كتحذير
        usedFallback = true;
        return 1.0;
    }

    private static double SaturationVaporPressure(double tempC) =>
        0.6108 * Math.Exp(17.27 * tempC / (tempC + 237.3));
}
