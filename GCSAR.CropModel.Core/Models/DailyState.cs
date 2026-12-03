using GCSAR.CropModel.Core.Enums;

namespace GCSAR.CropModel.Core.Models;

/// <summary>لقطة الحالة اليومية الكاملة الناتجة عن حلقة المحاكاة</summary>
public class DailyState
{
    public DateTime Date { get; set; }
    public GrowthStage Stage { get; set; }
    public double CumulativeGDD { get; set; }

    public double LeafAreaIndex { get; set; }
    public double AbovegroundBiomassKgHa { get; set; }
    public double RootDepthCm { get; set; }

    public double SoilWaterContentMm { get; set; }
    public double SoilNitrateKgHa { get; set; }

    public double PotentialTranspirationMm { get; set; }
    public double ActualTranspirationMm { get; set; }

    /// <summary>تبخر مباشر من سطح التربة (مم) - مستقل عن النتح النباتي، لا يدخل حساب النمو</summary>
    public double SoilEvaporationMm { get; set; }

    /// <summary>أعلى/أدنى درجة حرارة هذا اليوم (°م) - محفوظة للرسم البياني لبيانات الطقس</summary>
    public double MaxTempC { get; set; }
    public double MinTempC { get; set; }

    /// <summary>التبخر-نتح المرجعي (ET0، بنمان-مونتيث) - القيمة الخام قبل ضربها بـfIPAR</summary>
    public double ReferenceET0Mm { get; set; }

    /// <summary>كمية الري الفعلية المُطبَّقة هذا اليوم (مم) - سواء من جدول ثابت أو تلقائي</summary>
    public double IrrigationAppliedMm { get; set; }
    /// <summary>كمية الأزوت الفعلية المُطبَّقة هذا اليوم (كغ/هـ) - من الجدول أو التعزيز التلقائي</summary>
    public double FertilizationAppliedKgNHa { get; set; }

    /// <summary>SWDF = النتح الفعلي / النتح الكامن</summary>
    public double WaterStressFactor { get; set; }

    /// <summary>NDF = الامتصاص الفعلي للأزوت / الطلب</summary>
    public double NitrogenStressFactor { get; set; }

    /// <summary>Ks الحراري - 1.0 = بلا إجهاد حراري، 0.0 = إجهاد تام (منحنى درجات حرارة قاعدية)</summary>
    public double ThermalStressFactor { get; set; }
}
