namespace GCSAR.CropModel.Core.Interfaces;

/// <summary>
/// يسمح لطبقتي المعايرة وتحليل الحساسية بالتعامل مع أي مجموعة بارامترات كمتجه أرقام عام،
/// دون معرفة أسمائها الحقيقية أو أين تُخزَّن. هذا هو مفتاح الفصل بين الطبقات:
/// وحدة موريس أو أي خوارزمية معايرة تتعامل فقط مع GetValues/SetValues/GetBounds،
/// ولا تعرف شيئًا عن CropParameters نفسها.
/// </summary>
public interface IParameterSet
{
    IReadOnlyList<string> ParameterNames { get; }

    double[] GetValues();

    void SetValues(double[] values);

    /// <summary>الحدود الدنيا والعليا المعقولة لكل بارامتر، بنفس ترتيب ParameterNames</summary>
    (double Min, double Max)[] GetBounds();
}
