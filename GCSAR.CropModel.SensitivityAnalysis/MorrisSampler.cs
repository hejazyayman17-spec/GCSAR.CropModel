namespace GCSAR.CropModel.SensitivityAnalysis;

/// <summary>
/// مولّد مسارات موريس (Morris One-At-a-Time) في فضاء بارامترات مُطبَّع [0,1].
/// كل مسار: نقطة بداية عشوائية على شبكة منفصلة، ثم k خطوة (k = عدد البارامترات)،
/// كل خطوة تُحرّك بارامترًا واحدًا فقط بمقدار ثابت Δ باتجاه عشوائي (+ أو -).
/// الترتيب الذي تُحرَّك به البارامترات عبر الخطوات عشوائي أيضًا لكل مسار.
/// </summary>
public class MorrisSampler
{
    private readonly int _levels;
    private readonly double _delta;
    private readonly Random _rng;

    public MorrisSampler(int levels, int? seed = null)
    {
        if (levels < 2)
            throw new ArgumentException("عدد المستويات يجب أن يكون 2 على الأقل", nameof(levels));

        _levels = levels;
        _delta = levels / (2.0 * (levels - 1)); // الخطوة الموصى بها في طريقة موريس الأصلية (1991)
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    /// <summary>يولّد مسارًا واحدًا لعدد k من البارامترات - مصفوفة من (k+1) نقطة، كل نقطة بطول k</summary>
    public double[][] GenerateTrajectory(int k)
    {
        var grid = Enumerable.Range(0, _levels).Select(i => i / (double)(_levels - 1)).ToArray();

        var x0 = new double[k];
        for (int i = 0; i < k; i++)
        {
            var validStartPoints = grid.Where(v => v + _delta <= 1.0 + 1e-9).ToArray();
            if (validStartPoints.Length == 0) validStartPoints = new[] { 0.0 };
            x0[i] = validStartPoints[_rng.Next(validStartPoints.Length)];
        }

        var stepOrder = Enumerable.Range(0, k).OrderBy(_ => _rng.Next()).ToArray();
        var stepSign = stepOrder.Select(_ => _rng.Next(2) == 0 ? 1 : -1).ToArray();

        var trajectory = new List<double[]> { (double[])x0.Clone() };
        var current = (double[])x0.Clone();

        for (int step = 0; step < k; step++)
        {
            current = (double[])current.Clone();
            int paramIndex = stepOrder[step];

            double newValue = current[paramIndex] + stepSign[step] * _delta;
            // في حال خرج عن [0,1] بسبب التقريب العددي (حالة نادرة)، نعكس الاتجاه
            if (newValue < -1e-9 || newValue > 1.0 + 1e-9)
                newValue = current[paramIndex] - stepSign[step] * _delta;

            current[paramIndex] = Math.Clamp(newValue, 0.0, 1.0);
            trajectory.Add((double[])current.Clone());
        }

        return trajectory.ToArray();
    }
}
