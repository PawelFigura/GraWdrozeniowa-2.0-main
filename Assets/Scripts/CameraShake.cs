using UnityEngine;

/// <summary>Statyczny system trauma-shake. Offset = trauma^2 * MaxOffset (noise Perlina).</summary>
public static class CameraShake
{
    public static bool Enabled = true;
    public static float MaxOffset = 0.7f;        // jednostki świata przy trauma = 1
    public static float Frequency = 24f;
    public static float DecayPerSecond = 1.6f;
    public static float MaxTrauma = 0.85f;
    public static float ScaleMultiplier = 1f;    // ustawiane przez CombatJuice (zależnie od zoomu kamery)

    private static float trauma;
    private static float time;
    private static int lastFrame = -1;
    private static Vector2 cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        trauma = 0f;
        time = 0f;
        lastFrame = -1;
        cached = Vector2.zero;
    }

    public static void AddTrauma(float amount)
    {
        if (!Enabled || amount <= 0f)
        {
            return;
        }

        trauma = Mathf.Min(MaxTrauma, trauma + amount);
    }

    public static void Clear()
    {
        trauma = 0f;
        cached = Vector2.zero;
    }

    /// <summary>Liczone raz na klatkę. Przy pauzie (timeScale 0) zwraca zero i nie zużywa traumy.</summary>
    public static Vector2 GetOffset()
    {
        if (lastFrame == Time.frameCount)
        {
            return cached;
        }

        lastFrame = Time.frameCount;

        if (!Enabled)
        {
            trauma = 0f;
            cached = Vector2.zero;
            return cached;
        }

        if (Time.timeScale <= 0f || trauma <= 0.0001f)
        {
            cached = Vector2.zero;
            return cached;
        }

        float dt = Time.unscaledDeltaTime;
        time += dt * Frequency;

        float shake = trauma * trauma;
        float x = (Mathf.PerlinNoise(time, 0.37f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(0.91f, time + 31.7f) - 0.5f) * 2f;
        cached = new Vector2(x, y) * (MaxOffset * ScaleMultiplier * shake);

        trauma = Mathf.Max(0f, trauma - DecayPerSecond * dt);
        return cached;
    }
}