namespace GCSAR.CropModel.Core.Models;

/// <summary>موقع جغرافي - خط العرض والارتفاع، مطلوبان لحساب الإشعاع خارج الغلاف الجوي والضغط الجوي في معادلة بنمان-مونتيث</summary>
public class SiteLocation
{
    public string Name { get; set; } = string.Empty;
    public double LatitudeDegrees { get; set; }
    public double ElevationM { get; set; }
}
