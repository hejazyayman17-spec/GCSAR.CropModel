namespace GCSAR.CropModel.Core.Models;

/// <summary>سجل الطقس اليومي - مدخل مباشر لموازنتي الماء والنمو</summary>
public class WeatherRecord
{
    public DateTime Date { get; set; }
    public double MaxTempC { get; set; }
    public double MinTempC { get; set; }

    /// <summary>الإشعاع الشمسي الساقط، ميغاجول/م2/يوم</summary>
    public double SolarRadiationMJ { get; set; }

    public double PrecipitationMm { get; set; }
    public double VaporPressureDeficitKPa { get; set; }
    public double WindSpeedMs { get; set; }

    /// <summary>
    /// التبخر-نتح المرجعي ET0، مم/يوم. اختياري الآن - إن تُرك عند 0، يحسبه المحرك
    /// تلقائيًا ببنمان-مونتيث الكاملة (PenmanMonteithModule). ضع قيمة موجبة هنا فقط
    /// إذا كانت لديك ET0 محسوبة مسبقًا من مصدر آخر (محطة رصد، مثلاً) تريد استخدامها كتجاوز.
    /// </summary>
    public double ReferenceET0Mm { get; set; }
}
