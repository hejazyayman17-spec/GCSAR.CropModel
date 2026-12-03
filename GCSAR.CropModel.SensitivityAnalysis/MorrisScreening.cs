using GCSAR.CropModel.Core.Interfaces;

namespace GCSAR.CropModel.SensitivityAnalysis;

/// <summary>
/// μ* = متوسط القيمة المطلقة للآثار الأولية لهذا البارامتر → تأثيره الكلي على الناتج.
/// σ = الانحراف المعياري لتلك الآثار → لاخطية البارامتر أو تفاعله مع بارامترات أخرى.
/// </summary>
public record MorrisResult(string ParameterName, double MuStar, double Sigma, int SampleCount);

/// <summary>
/// تنفيذ طريقة موريس (Morris, 1991) لفرز البارامترات حسب تأثيرها الفعلي على ناتج
/// أي دالة تقييم - مبني حصريًا ضد IParameterSet وFunc&lt;double&gt;، دون أي معرفة
/// بـ ISimulationEngine أو CropParameters تحديدًا. هذا يعني أن هذه الوحدة تعمل على
/// أي محرك محاكاة مستقبلي، أو حتى على معاملات تربة/إدارة بدل معاملات المحصول،
/// طالما وُجد محوّل IParameterSet مناسب.
/// </summary>
public static class MorrisScreening
{
    /// <param name="parameters">مجموعة البارامترات المراد فحصها (يُعدَّل محتواها الداخلي أثناء التنفيذ)</param>
    /// <param name="evaluate">
    /// دالة تُشغَّل بعد كل استدعاء لـ parameters.SetValues(...) وتُعيد ناتجًا رقميًا واحدًا
    /// (مثل الغلة كغ/هـ). أعِد double.NaN إن فشلت المحاكاة لهذه المجموعة تحديدًا -
    /// سيتم تجاهل أي أثر أولي ناتج عن قيمة NaN تلقائيًا دون إيقاف التحليل كاملًا.
    /// </param>
    /// <param name="trajectories">عدد المسارات العشوائية (10-20 عادة كافٍ للفرز الأولي)</param>
    /// <param name="levels">عدد مستويات الشبكة المنفصلة (4 قيمة نموذجية شائعة)</param>
    public static List<MorrisResult> Run(
        IParameterSet parameters,
        Func<double> evaluate,
        int trajectories = 15,
        int levels = 4,
        int? seed = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(evaluate);

        var names = parameters.ParameterNames;
        var bounds = parameters.GetBounds();
        int k = names.Count;

        if (k == 0)
            return new List<MorrisResult>();

        var sampler = new MorrisSampler(levels, seed);
        var effects = names.ToDictionary(n => n, _ => new List<double>());

        for (int r = 0; r < trajectories; r++)
        {
            var trajectory = sampler.GenerateTrajectory(k);
            var outputs = new double[trajectory.Length];

            for (int step = 0; step < trajectory.Length; step++)
            {
                var scaledValues = new double[k];
                for (int i = 0; i < k; i++)
                    scaledValues[i] = bounds[i].Min + trajectory[step][i] * (bounds[i].Max - bounds[i].Min);

                parameters.SetValues(scaledValues);
                outputs[step] = evaluate();
            }

            for (int step = 0; step < k; step++)
            {
                int changedIndex = FindChangedParameterIndex(trajectory[step], trajectory[step + 1]);
                double normalizedDelta = trajectory[step + 1][changedIndex] - trajectory[step][changedIndex];

                if (Math.Abs(normalizedDelta) < 1e-12) continue;
                if (double.IsNaN(outputs[step]) || double.IsNaN(outputs[step + 1])) continue;

                double actualDelta = normalizedDelta * (bounds[changedIndex].Max - bounds[changedIndex].Min);
                double elementaryEffect = (outputs[step + 1] - outputs[step]) / actualDelta;

                effects[names[changedIndex]].Add(elementaryEffect);
            }
        }

        return names.Select(name =>
        {
            var ee = effects[name];
            if (ee.Count == 0)
                return new MorrisResult(name, 0.0, 0.0, 0);

            double muStar = ee.Select(Math.Abs).Average();
            double mean = ee.Average();
            double sigma = Math.Sqrt(ee.Select(v => Math.Pow(v - mean, 2)).Average());

            return new MorrisResult(name, muStar, sigma, ee.Count);
        }).ToList();
    }

    private static int FindChangedParameterIndex(double[] before, double[] after)
    {
        for (int i = 0; i < before.Length; i++)
        {
            if (Math.Abs(after[i] - before[i]) > 1e-9)
                return i;
        }
        // لن يحدث عمليًا (كل خطوة في المسار تُغيّر بارامترًا واحدًا بالتصميم) -
        // لكن نرجع 0 بدل رمي استثناء لضمان ألا يوقف هذا تحليلًا طويلًا بالكامل
        return 0;
    }
}
