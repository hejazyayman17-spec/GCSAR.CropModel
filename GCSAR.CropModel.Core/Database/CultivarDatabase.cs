using Microsoft.Data.Sqlite;
using System.Text.Json;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Database;

/// <summary>
/// قاعدة بيانات SQLite لحفظ واسترجاع معاملات الأصناف.
/// ملف واحد (.db) يُنشأ تلقائياً بجانب الـ.exe — لا تثبيت مطلوب.
///
/// التصميم: جدول واحد CropCultivars مع ParametersJson (TEXT) بدل أعمدة
/// منفصلة لكل معامل — إضافة معاملات جديدة لاحقاً لا تكسر البيانات القديمة.
/// </summary>
public class CultivarDatabase : IDisposable
{
    private readonly SqliteConnection _conn;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = false,
        IncludeFields = false
    };

    /// <summary>
    /// مسار الملف: بجانب الـ.exe دائماً (لا يتبع المجلد الحالي للتشغيل، فاختصار سطح المكتب
    /// أو التشغيل من برنامج آخر كانا يُنشئان قاعدة فارغة في مكان آخر).
    /// إن كان مجلد البرنامج غير قابل للكتابة (Program Files مثلاً) نعود إلى %LocalAppData%\GCSAR.CropModel.
    /// </summary>
    private static string ResolveDefaultPath(string fileName)
    {
        if (Path.IsPathRooted(fileName)) return fileName;
        string baseDir = AppContext.BaseDirectory;
        try
        {
            string probe = Path.Combine(baseDir, ".write_test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return Path.Combine(baseDir, fileName);
        }
        catch
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GCSAR.CropModel");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, fileName);
        }
    }

    public CultivarDatabase(string dbPath = "gcsar_cultivars.db")
    {
        _conn = new SqliteConnection($"Data Source={ResolveDefaultPath(dbPath)}");
        _conn.Open();
        InitializeSchema();
    }

    private void InitializeSchema()
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS CropCultivars (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                CropName        TEXT NOT NULL,
                CultivarName    TEXT NOT NULL,
                Source          TEXT,
                CalibrationDate TEXT,
                Notes           TEXT,
                ParametersJson  TEXT NOT NULL,
                CreatedAt       TEXT DEFAULT (datetime('now')),
                UNIQUE(CropName, CultivarName)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>حفظ أو تحديث صنف (UPSERT)</summary>
    public void SaveCultivar(CultivarRecord record)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO CropCultivars
                (CropName, CultivarName, Source, CalibrationDate, Notes, ParametersJson)
            VALUES ($crop, $cultivar, $source, $date, $notes, $json)
            ON CONFLICT(CropName, CultivarName) DO UPDATE SET
                Source          = excluded.Source,
                CalibrationDate = excluded.CalibrationDate,
                Notes           = excluded.Notes,
                ParametersJson  = excluded.ParametersJson;
            """;
        cmd.Parameters.AddWithValue("$crop",     record.CropName);
        cmd.Parameters.AddWithValue("$cultivar", record.CultivarName);
        cmd.Parameters.AddWithValue("$source",   record.Source ?? "");
        cmd.Parameters.AddWithValue("$date",     record.CalibrationDate ?? DateTime.Today.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$notes",    record.Notes ?? "");
        cmd.Parameters.AddWithValue("$json",     JsonSerializer.Serialize(record.Parameters, _jsonOptions));
        cmd.ExecuteNonQuery();
    }

    /// <summary>استرجاع كل الأصناف (للعرض في القائمة)</summary>
    public List<CultivarSummary> GetAllCultivars()
    {
        var list = new List<CultivarSummary>();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, CropName, CultivarName, Source, CalibrationDate, Notes
            FROM CropCultivars ORDER BY CropName, CultivarName
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(new CultivarSummary(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3),
                reader.IsDBNull(4) ? "" : reader.GetString(4),
                reader.IsDBNull(5) ? "" : reader.GetString(5)));
        return list;
    }

    /// <summary>تحميل معاملات صنف محدد بالـId</summary>
    public CropParameters? LoadParameters(long id)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT ParametersJson FROM CropCultivars WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        var json = cmd.ExecuteScalar() as string;
        return json is null ? null : JsonSerializer.Deserialize<CropParameters>(json, _jsonOptions);
    }

    /// <summary>حذف صنف بالـId</summary>
    public void DeleteCultivar(long id)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "DELETE FROM CropCultivars WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void Dispose() => _conn.Dispose();
}

public record CultivarRecord(
    string CropName,
    string CultivarName,
    CropParameters Parameters,
    string? Source = null,
    string? CalibrationDate = null,
    string? Notes = null);

public record CultivarSummary(
    long Id,
    string CropName,
    string CultivarName,
    string Source,
    string CalibrationDate,
    string Notes);
