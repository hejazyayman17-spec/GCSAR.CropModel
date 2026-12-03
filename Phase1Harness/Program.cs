using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Core.Profiles;
namespace Harness;

public static class Program
{
    static Func<string, CropParameters, (CropParameters, Action<SoilProfile>?)> Before => (n, c) => (c, null);
    static Func<string, CropParameters, (CropParameters, Action<SoilProfile>?)> After => (n, c) =>
    {
        // المسار الكامل: ترحيل ← JSON v2 ← تحميل ← تركيب (كما سيحدث في التطبيق)
        var m = ProfileJson.LoadAny(ProfileJson.Serialize(LegacyMigrator.Migrate(c)));
        var composed = ProfileComposer.ComposeLegacyEquivalent(m, new SoilProfile());
        return (composed, s => m.Defaults.ApplyTo(s));
    };

    public static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "";
        string weatherDefault = Environment.GetEnvironmentVariable("GCSAR_WEATHER") ?? "AsSafira_Weather_2024_2025.csv";

        if (cmd == "gate")
        {
            // بوابة المرحلة الأولى كاملة: بصمة المحرك قبل/بعد على نفس الجهاز والبناء
            string weather = args.Length > 1 ? args[1] : weatherDefault;
            var before = GoldenMaster.Run(weather, Before);
            var after = GoldenMaster.Run(weather, After);
            int diff = 0;
            for (int i = 0; i < before.Count; i++)
                if (before[i] != after[i]) { diff++; Console.WriteLine("اختلاف: " + before[i].Split('|')[0] + " / " + before[i].Split('|')[1]); }
            Console.WriteLine(diff == 0
                ? $"PASS  بوابة المطابقة الحرفية: {before.Count} حالة، {before.Select(l => l.Split('|')[^1]).Distinct().Count()} بصمة فريدة، صفر اختلاف"
                : $"FAIL  {diff} حالة مختلفة من {before.Count}");
            return diff == 0 ? 0 : 3;
        }
        if (cmd == "harvest-tests") return HarvestTests.Run(args.Length > 1 ? args[1] : weatherDefault);
        if (cmd == "golden-diff")
        {
            // مقارنة بصمتين محفوظتين (قبل/بعد تعديل المحرك): يعرض الحالات المختلفة فقط
            // (بوابة gate تقارن المسار القديم بالجديد على نفس المحرك، فلا تكشف تغيير المحرك نفسه)
            var a = File.ReadAllLines(args[1]);
            var b = File.ReadAllLines(args[2]);
            if (a.Length != b.Length) { Console.WriteLine($"FAIL  عدد الحالات مختلف: {a.Length} مقابل {b.Length}"); return 3; }
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == b[i]) continue;
                diff++;
                var pa = a[i].Split('|'); var pb = b[i].Split('|');
                Console.WriteLine($"اختلاف: {pa[0]} / {pa[1]}  | الغلة {pa[3]} -> {pb[3]} | الكتلة {pa[4]} -> {pb[4]} | الأيام {pa[5]} -> {pb[5]}");
            }
            Console.WriteLine($"{diff} حالة مختلفة من {a.Length}");
            return 0;
        }
        if (cmd == "n-diag") { NitrogenDiag.Run(args.Length > 1 ? args[1] : weatherDefault); return 0; }
        if (cmd == "diag3") { Diag3.Run(args.Length > 1 ? args[1] : weatherDefault); return 0; }
        if (cmd == "diag2") { Diag2.Run(args.Length > 1 ? args[1] : weatherDefault); return 0; }
        if (cmd == "diag") { Diag.Run(args.Length > 1 ? args[1] : weatherDefault); return 0; }
        if (cmd == "calib-tests") return CalibratorTests.Run(args.Length > 1 ? args[1] : weatherDefault);
        if (cmd == "derive") { CalibratorTests.Derive(weatherDefault, args[1], args[2], args.Skip(3)); return 0; }
        if (cmd == "tests") return MigrationTests.Run(args.Length > 1 ? args[1] : "dbrows");
        if (cmd == "golden" || cmd == "golden-after")
        {
            string weather = args.Length > 2 ? args[2] : weatherDefault;
            var lines = GoldenMaster.Run(weather, cmd == "golden" ? Before : After);
            File.WriteAllLines(args[1], lines);
            Console.WriteLine($"{cmd}: {lines.Count} حالة -> {args[1]}");
            return 0;
        }
        Console.WriteLine("الأوامر:\n  gate [weather.csv]        بوابة المطابقة الحرفية قبل/بعد\n  tests [dbrowsDir]         اختبارات الترحيل والنقاء\n  golden <out> [weather]    بصمة المسار القديم\n  golden-after <out> [weather]  بصمة المسار الجديد");
        return 1;
    }
}
