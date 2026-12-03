using GCSAR.CropModel.Core.Models;

namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>وحدة فرعية قابلة للاستبدال - حساب التبخر-نتح المرجعي ET0 (مم/يوم)</summary>
public interface IReferenceEvapotranspirationModule
{
    double Compute(WeatherRecord weather, SiteLocation site);
}
