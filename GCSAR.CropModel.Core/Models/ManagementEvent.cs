namespace GCSAR.CropModel.Core.Models;

public enum ManagementEventType
{
    Sowing,
    Irrigation,
    Fertilization,
    Harvest
}

public class ManagementEvent
{
    public DateTime Date { get; set; }
    public ManagementEventType Type { get; set; }

    /// <summary>يُستخدم فقط مع Irrigation، مم</summary>
    public double AmountMm { get; set; }

    /// <summary>يُستخدم فقط مع Fertilization، كغ أزوت/هـ</summary>
    public double AmountKgNHa { get; set; }
}
