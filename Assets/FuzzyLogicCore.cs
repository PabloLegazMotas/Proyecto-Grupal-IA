using UnityEngine;

public static class FuzzyLogicCore
{
    // Trapezoidal membership function
    public static float Trap(float x, float a, float b, float c, float d)
    {
        if (x < a || x > d) return 0f;   // <- antes era <= y >=
        if (x >= b && x <= c) return 1f;

        if (x >= a && x < b) return (x - a) / Mathf.Max(0.0001f, (b - a));
        return (d - x) / Mathf.Max(0.0001f, (d - c));
    }


    // Triangular membership function
    public static float Tri(float x, float a, float b, float c)
    {
        if (x <= a || x >= c) return 0f;
        if (Mathf.Abs(x - b) < 0.0001f) return 1f;
        if (x > a && x < b) return Mathf.InverseLerp(a, b, x);
        return Mathf.InverseLerp(c, b, x);
    }

    // Mamdani operators
    public static float AND(float a, float b) => Mathf.Min(a, b);
    public static float OR(float a, float b) => Mathf.Max(a, b);

    /// <summary>
    /// Defuzzificación estilo Sugeno para 3 salidas.
    /// Interpreta outPatrol/outAttack/outFlee como "fuerzas de activación de reglas" y genera pesos crisp.
    /// w_i = out_i / sum(out)
    /// Esto equivale a un promedio ponderado con singletons (Sugeno) y produce decisión continua.
    /// </summary>
    public static void DefuzzifyWeightsSugeno3(ref float outPatrol, ref float outAttack, ref float outFlee)
    {
        float sum = Mathf.Max(0.0001f, outPatrol + outAttack + outFlee);
        outPatrol /= sum;
        outAttack /= sum;
        outFlee   /= sum;
    }
}
