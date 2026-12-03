using System.Drawing;

namespace GCSAR.CropModel.UI;

/// <summary>
/// نظام ألوان موحَّد للواجهة - تحديث بصري شامل بلا أي تغيير وظيفي. الألوان مستوحاة
/// من هوية زراعية علمية: أزرق سماء/ماء + أخضر محصول + أصفر ذهبي (سنابل/شمس)، بدل
/// النيلي/الأسود الذي كان في النسخة السابقة رغم أن هذا التعليق نفسه كان يصف نية
/// "أخضر أساسي ولمسات دافئة" لم تكن مطبَّقة فعليًا. الآن مطبَّقة حرفيًا.
/// جميع أسماء الخصائص وأنواعها بلا أي تغيير - فقط قيم الألوان اختلفت، لضمان توافق
/// كامل مع أي استخدام لها في بقية المشروع (Core/Engine/Sandbox/UI).
/// </summary>
public static class Theme
{
    public static readonly Color Primary = ColorTranslator.FromHtml("#0E6BA8");        // أزرق سماء/ماء عميق - خلفية الترويسة العلوية
    public static readonly Color PrimaryDark = ColorTranslator.FromHtml("#0B4F3B");    // أخضر محصول داكن - خلفية الشريط الجانبي
    public static readonly Color Accent = ColorTranslator.FromHtml("#FFC107");         // أصفر ذهبي - المؤشرات النشطة واللمسات البارزة
    public static readonly Color Secondary = ColorTranslator.FromHtml("#14B8A6");      // تركواز - جسر بصري بين الأخضر والأزرق
    public static readonly Color Warning = ColorTranslator.FromHtml("#F59E0B");        // كهرماني - تنبيهات (من عائلة الأصفر)
    public static readonly Color Background = ColorTranslator.FromHtml("#F3F7F1");     // خلفية بيضاء بلمسة خضراء خفيفة جدًا
    public static readonly Color SurfaceLight = ColorTranslator.FromHtml("#FFFFFF");   // بطاقات/لوحات بيضاء نظيفة
    public static readonly Color SurfaceElevated = ColorTranslator.FromHtml("#FFF6DA"); // خلفية بطاقات مميزة - ذهبي فاتح جدًا
    public static readonly Color BorderSoft = ColorTranslator.FromHtml("#D7E4D2");     // حدود ناعمة بلمسة خضراء
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#123024");    // نص أساسي - أخضر داكن جدًا (شبه أسود)
    public static readonly Color TextSecondary = ColorTranslator.FromHtml("#4B5D52");  // نص ثانوي - رمادي بلمسة خضراء
    public static readonly Color Glow = ColorTranslator.FromHtml("#C7F9CC");           // لمسة خضراء ناعمة (بلا تغيير - كانت مناسبة أصلًا)
    public static readonly Color AccentSoft = ColorTranslator.FromHtml("#FFF3C4");     // خُفّية صفراء ناعمة - تطابق Accent الجديد

    public static readonly Font TitleFont = new("Segoe UI", 14f, FontStyle.Bold);
    public static readonly Font SectionFont = new("Segoe UI", 12.5f, FontStyle.Bold);
    public static readonly Font BodyFont = new("Segoe UI", 11f);
    public static readonly Font SmallFont = new("Segoe UI", 10f);
}
