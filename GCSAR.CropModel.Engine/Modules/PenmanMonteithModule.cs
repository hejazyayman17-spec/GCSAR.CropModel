using GCSAR.CropModel.Core.Interfaces;
using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Engine.Modules;

/// <summary>
/// معادلة بنمان-مونتيث المرجعية القياسية الكاملة (FAO-56 Allen et al. 1998) -
/// تستبدل الصيغة التقريبية المؤقتة (0.18×Rs + 0.05×Tmax) التي استُخدمت في اللبنات الأولى.
/// تفترض محصولًا مرجعيًا (عشب قصير، ألبيدو 0.23) كما يوصي المرجع القياسي.
/// </summary>
public class PenmanMonteithModule : IReferenceEvapotranspirationModule
{
    private const double Albedo = 0.23;
    private const double StefanBoltzmann = 4.903e-9; // MJ K^-4 m^-2 day^-1
    private const double SolarConstant = 0.0820;      // MJ m^-2 min^-1

    public double Compute(WeatherRecord weather, SiteLocation site)
    {
        double tMax = weather.MaxTempC;
        double tMin = weather.MinTempC;
        double tMean = (tMax + tMin) / 2.0;

        // الضغط الجوي والثابت السيكرومتري (يعتمدان على الارتفاع عن سطح البحر)
        double pressureKPa = 101.3 * Math.Pow((293.0 - 0.0065 * site.ElevationM) / 293.0, 5.26);
        double psychrometricConstant = 0.000665 * pressureKPa;

        // ميل منحنى ضغط بخار الماء المشبع عند متوسط الحرارة
        double slopeVaporPressure = 4098.0 * (0.6108 * Math.Exp(17.27 * tMean / (tMean + 237.3)))
            / Math.Pow(tMean + 237.3, 2);

        double eTmax = 0.6108 * Math.Exp(17.27 * tMax / (tMax + 237.3));
        double eTmin = 0.6108 * Math.Exp(17.27 * tMin / (tMin + 237.3));
        double es = (eTmax + eTmin) / 2.0;
        double ea = Math.Max(0.0, es - weather.VaporPressureDeficitKPa);

        // الإشعاع خارج الغلاف الجوي Ra
        double latitudeRad = site.LatitudeDegrees * Math.PI / 180.0;
        int dayOfYear = weather.Date.DayOfYear;
        double dr = 1.0 + 0.033 * Math.Cos(2.0 * Math.PI / 365.0 * dayOfYear);
        double solarDeclination = 0.409 * Math.Sin(2.0 * Math.PI / 365.0 * dayOfYear - 1.39);
        double sunsetHourAngle = Math.Acos(Math.Clamp(
            -Math.Tan(latitudeRad) * Math.Tan(solarDeclination), -1.0, 1.0));

        double ra = (24.0 * 60.0 / Math.PI) * SolarConstant * dr *
            (sunsetHourAngle * Math.Sin(latitudeRad) * Math.Sin(solarDeclination)
             + Math.Cos(latitudeRad) * Math.Cos(solarDeclination) * Math.Sin(sunsetHourAngle));

        // ✅ تقدير الإشعاع بمعادلة Hargreaves-Samani (1985) إن كان Rs مفقوداً أو صفراً
        // Rs_estimated = kRs × √(Tmax - Tmin) × Ra
        // kRs = 0.16 للمناطق الداخلية (Hargreaves 1994؛ FAO-56 المعادلة 50)
        double rs = weather.SolarRadiationMJ;
        if (rs <= 0 || double.IsNaN(rs))
        {
            double tRange = Math.Max(0.0, tMax - tMin);
            rs = 0.16 * Math.Sqrt(tRange) * ra;  // ميغاجول/م²/يوم
        }

        double rso = (0.75 + 2e-5 * site.ElevationM) * ra;
        double rns = (1.0 - Albedo) * rs;

        double tMaxK = tMax + 273.16;
        double tMinK = tMin + 273.16;
        double rsRsoRatio = rso > 1e-6 ? Math.Clamp(rs / rso, 0.0, 1.0) : 1.0;

        double rnl = StefanBoltzmann * ((Math.Pow(tMaxK, 4) + Math.Pow(tMinK, 4)) / 2.0)
            * (0.34 - 0.14 * Math.Sqrt(ea))
            * (1.35 * rsRsoRatio - 0.35);

        double netRadiation = rns - rnl;

        double u2 = weather.WindSpeedMs;
        const double soilHeatFlux = 0.0;

        double numerator = 0.408 * slopeVaporPressure * (netRadiation - soilHeatFlux)
            + psychrometricConstant * (900.0 / (tMean + 273.0)) * u2 * (es - ea);
        double denominator = slopeVaporPressure + psychrometricConstant * (1.0 + 0.34 * u2);

        return Math.Max(0.0, numerator / denominator);
    }
}
