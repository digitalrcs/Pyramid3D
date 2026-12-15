using UnityEngine;

// Each mesh is hinged at its own pivot. The spring-out, wind-up and collapse
// run on the same clock as the rest of the enemies.
internal sealed class ToyMotion
{
    readonly Transform body, left, right, bill;
    internal readonly string call;
    float phase, age;
    Vector3 start;
    internal bool Emerging => age < .72f;

    internal void EmergeFrom(Vector3 point)
    {
        start = body.parent.InverseTransformPoint(point);
        body.localPosition = start;
    }

    internal ToyMotion(Transform model, EnemyKind kind)
    {
        body = model;
        bool duck = kind == EnemyKind.RubberDuck;
        call = duck ? "toy_duck" : "toy_dog";
        left = body.Find(duck ? "WingL" : "FootL");
        right = body.Find(duck ? "WingR" : "FootR");
        bill = body.Find("Bill");
        body.localScale = Vector3.one * .05f;
    }

    internal void Animate(bool walking, float raise)
    {
        age += Time.deltaTime;
        phase += (walking ? 16 : 6) * Time.deltaTime;
        float step = Mathf.Sin(phase);
        float spring = Mathf.Clamp01(age / .48f);
        float pop = Mathf.Sin(spring * Mathf.PI);
        float bounce = Mathf.Abs(step) * (walking ? .091f : .019f);
        body.localScale = Vector3.one * (Mathf.SmoothStep(.05f, 1, Mathf.Min(spring * 1.7f, 1)) + pop * .09f);
        body.localPosition = start * (1 - spring) + Vector3.up * (bounce + pop * .31f + Mathf.Abs(raise) * .09f);
        body.localRotation = Quaternion.Euler(-16 * raise, 0, step * (walking ? 8 : 3));
        if (bill)
        {
            float flap = 16 + 14 * step + 24 * raise;
            left.localRotation = Quaternion.Euler(0, 0, -flap);
            right.localRotation = Quaternion.Euler(0, 0, flap);
            bill.localRotation = Quaternion.Euler(6 + 6 * step + 18 * raise, 0, 0);
        }
        else
        {
            float kick = walking ? 34 * step : 3 * step;
            left.localRotation = Quaternion.Euler(kick, 0, 0);
            right.localRotation = Quaternion.Euler(-kick, 0, 0);
        }
    }

    internal bool Deflate(float seconds)
    {
        float t = Mathf.Clamp01(seconds / .64f);
        float width = (1 + .25f * Mathf.Sin(t * Mathf.PI)) * (1 - Mathf.SmoothStep(0, 1, t * t));
        body.localRotation = Quaternion.Euler(0, 270 * t, 0);
        body.localPosition = Vector3.up * (.22f * Mathf.Sin(Mathf.PI * t));
        body.localScale = new Vector3(width, Mathf.Pow(1 - t, 2), width);
        return t >= 1;
    }
}
