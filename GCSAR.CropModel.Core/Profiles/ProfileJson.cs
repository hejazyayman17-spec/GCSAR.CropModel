using System.Text.Json;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Profiles;

/// <summary>تسلسل JSON للصيغة الجديدة، وتحميل ذكي يتعرّف على الصيغة القديمة ويرحّلها تلقائياً.</summary>
public static class ProfileJson
{
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = false, IncludeFields = false };

    public static string Serialize(MigratedCultivar m) => JsonSerializer.Serialize(m, Opt);

    public static bool IsV2(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        return r.ValueKind == JsonValueKind.Object
            && r.TryGetProperty("Profile", out var pr) && pr.ValueKind == JsonValueKind.Object
            && pr.TryGetProperty("SchemaVersion", out var sv) && sv.ValueKind == JsonValueKind.Number && sv.GetInt32() >= 2;
    }

    /// <summary>يقبل الصيغتين: v2 مباشرة، أو CropParameters القديمة فتُرحَّل.</summary>
    public static MigratedCultivar LoadAny(string json)
    {
        if (IsV2(json)) return JsonSerializer.Deserialize<MigratedCultivar>(json, Opt)!;
        var legacy = JsonSerializer.Deserialize<CropParameters>(json, Opt)
            ?? throw new InvalidDataException("تعذّر قراءة ملف الصنف.");
        return LegacyMigrator.Migrate(legacy);
    }
}
