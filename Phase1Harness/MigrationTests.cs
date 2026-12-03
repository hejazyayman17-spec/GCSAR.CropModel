using System.Reflection;
using System.Text.Json;
using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Core.Profiles;

namespace Harness;

public static class MigrationTests
{
    static int pass, fail;
    static void Check(string name, bool ok, string? detail = null)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}{(ok || detail == null ? "" : "  -> " + detail)}");
    }
    static string J(CropParameters c) => JsonSerializer.Serialize(c);

    static string FirstDiff(CropParameters a, CropParameters b)
    {
        var ja = JsonSerializer.SerializeToElement(a); var jb = JsonSerializer.SerializeToElement(b);
        foreach (var p in ja.EnumerateObject())
            if (!jb.TryGetProperty(p.Name, out var o) || o.GetRawText() != p.Value.GetRawText())
                return $"{p.Name}: {p.Value.GetRawText()} vs {(jb.TryGetProperty(p.Name, out var q) ? q.GetRawText() : "غائب")}";
        return "?";
    }

    /// <summary>ملف قديم "مسمَّم": كل معامل رقمي بقيمة فريدة، لكشف أي معامل لم يُنقل في الترحيل</summary>
    static CropParameters Poisoned()
    {
        double k = 1000.123456789; int i = 0;
        double Next() => k + (++i) * 0.987654321;
        var c = new CropParameters();
        foreach (var p in typeof(CropParameters).GetProperties().Where(p => p.CanWrite && p.PropertyType == typeof(double))) p.SetValue(c, Next());
        c.CropName = "اختبار"; c.CultivarName = "مسمَّم";
        var n = new NitrogenParameters();
        foreach (var p in typeof(NitrogenParameters).GetProperties().Where(p => p.PropertyType == typeof(double))) p.SetValue(n, Next());
        c.NitrogenParams = n;
        c.ThermalRequirements = Enum.GetValues<GrowthStage>().ToDictionary(g => g, _ => Next());
        return c;
    }

    static readonly string[] Forbidden =
    {
        "IrrigationEfficiency","AutoIrrigationTriggerFraction","ManagementRootDepthCapCm","SchedulingDepthCapCm",
        "TopLayerDepthMm","MineralizationLayerDepthMm","SoilBulkDensityGCm3","SoilOrganicNPercent","FractionMineralizableN",
        "InitialLeafAreaIndexAtEmergence","SeedlingBiomassKgHa"
    };
    static readonly Type[] ForbiddenTypes = { typeof(SoilProfile), typeof(SoilLayer), typeof(SiteLocation), typeof(WeatherRecord), typeof(ManagementEvent) };

    static void Walk(Type t, HashSet<Type> seen, List<string> names, List<Type> types)
    {
        if (!seen.Add(t)) return;
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            names.Add(p.Name);
            foreach (var x in Unwrap(p.PropertyType))
            {
                types.Add(x);
                if (x.Namespace == "GCSAR.CropModel.Core.Profiles") Walk(x, seen, names, types);
            }
        }
    }
    static IEnumerable<Type> Unwrap(Type t)
    {
        yield return t;
        if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) foreach (var u in Unwrap(a)) yield return u;
    }

    public static int Run(string dbRowsDir)
    {
        // ت١: ترحيل بلا فقد لكل أصناف الكود
        foreach (var (name, c) in GoldenMaster.AllCodeCultivars())
        {
            var back = ProfileComposer.ComposeLegacyEquivalent(LegacyMigrator.Migrate(c), new SoilProfile());
            Check($"ت١ ترحيل بلا فقد: {name}", J(back) == J(c), FirstDiff(c, back));
        }

        // ت٢-ت٣: الأصناف المحفوظة فعلياً في قاعدة بياناتك (صيغة قديمة ← v2 ← تركيب)
        foreach (var f in Directory.GetFiles(dbRowsDir, "*.json").OrderBy(x => x))
        {
            var json = File.ReadAllText(f);
            var orig = JsonSerializer.Deserialize<CropParameters>(json)!;
            string id = Path.GetFileNameWithoutExtension(f);
            Check($"ت٢ يُعرَّف كصيغة قديمة: صنف {id}", !ProfileJson.IsV2(json));
            var m = ProfileJson.LoadAny(json);
            Check($"ت٢ ترحيل بلا فقد: صنف {id} ({orig.CultivarName.Split('—')[0].Trim()})", J(ProfileComposer.ComposeLegacyEquivalent(m, new SoilProfile())) == J(orig));
            var v2 = ProfileJson.Serialize(m);
            Check($"ت٣ الصيغة الجديدة تُعرَّف v2: صنف {id}", ProfileJson.IsV2(v2));
            var m2 = ProfileJson.LoadAny(v2);
            Check($"ت٣ ذهاب وإياب v2 بلا فقد: صنف {id}", J(ProfileComposer.ComposeLegacyEquivalent(m2, new SoilProfile())) == J(orig));
            Check($"ت٣ ثبات التسلسل (idempotent): صنف {id}", ProfileJson.Serialize(m2) == v2);
            Check($"ت٣ الحالة المُعلَنة للملف المرحَّل: صنف {id}", m.Profile.Status == ProfileStatus.LegacyUnknownProvenance && !m.Profile.Domain.Defined);
        }

        // ت٤: ملف مسمَّم يكشف أي معامل مُهمَل
        var poison = Poisoned();
        var pb = ProfileComposer.ComposeLegacyEquivalent(ProfileJson.LoadAny(JsonSerializer.Serialize(poison)), new SoilProfile());
        Check("ت٤ اختبار التسميم: كل معامل رقمي ينتقل ويعود", J(pb) == J(poison), FirstDiff(poison, pb));

        // ت٥: نقاء ملف الصنف (مبدأ ١: لا بيئة ولا إدارة داخل الصنف)
        var names = new List<string>(); var types = new List<Type>();
        Walk(typeof(CultivarProfile), new HashSet<Type>(), names, types);
        var leaks = names.Intersect(Forbidden).ToList();
        Check("ت٥ نقاء الصنف: لا حقول بيئة/إدارة/ري/تربة", leaks.Count == 0, string.Join(",", leaks));
        var badTypes = types.Intersect(ForbiddenTypes).ToList();
        Check("ت٥ نقاء الصنف: لا أنواع موقع/تربة/طقس/إدارة", badTypes.Count == 0, string.Join(",", badTypes.Select(t => t.Name)));

        // ت٦: اتفاقية الزمن الحراري محفوظة مع الملف
        var any = ProfileJson.LoadAny(File.ReadAllText(Directory.GetFiles(dbRowsDir, "*.json").First()));
        Check("ت٦ الاتفاقية (Tbase/السقف) محفوظة داخل الصنف", any.Profile.Convention.UpperTemperatureCapC > 0 && any.Profile.Convention.BaseTemperatureC >= 0);

        Console.WriteLine($"\nالنتيجة: {pass} نجح، {fail} فشل");
        return fail == 0 ? 0 : 2;
    }
}
