using UnityEngine;

/// <summary>
/// Wspólna walidacja punktów (spawn wrogów, dropy). Maskę przeszkód ustawia EnemySpawner (pole Obstacle Layers).
/// Gdy maska jest pusta, każdy punkt uznawany jest za wolny (zachowanie jak dotychczas).
/// </summary>
public static class SpawnPointValidator
{
    public static LayerMask ObstacleMask;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ObstacleMask = 0;
    }

    public static bool HasMask => ObstacleMask.value != 0;

    public static bool IsFree(Vector2 point, float radius)
    {
        if (!HasMask)
        {
            return true;
        }

        return Physics2D.OverlapCircle(point, radius, ObstacleMask) == null;
    }

    public static bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        if (!HasMask)
        {
            return true;
        }

        return Physics2D.Linecast(from, to, ObstacleMask).collider == null;
    }

    /// <summary>
    /// Szuka wolnego punktu: najpierw sam punkt, potem losowe próby wokół niego (attempts),
    /// na końcu (opcjonalnie) przesuwa punkt krokami w stronę 'towards' (np. gracza).
    /// requireLineOfSight: między 'towards' a punktem nie może być przeszkody (wyklucza spawn za odciętą ścianą).
    /// clampHalfExtents: jeśli > 0, punkty są przycinane do prostokąta [-x,x] x [-y,y] (granice areny).
    /// </summary>
    public static bool TryFindFreePoint(
        Vector2 desired,
        Vector2 towards,
        float radius,
        int attempts,
        float jitter,
        bool requireLineOfSight,
        bool pullTowardIfBlocked,
        float maxPull,
        Vector2 clampHalfExtents,
        out Vector2 result)
    {
        attempts = Mathf.Max(1, attempts);

        for (int i = 0; i < attempts; i++)
        {
            Vector2 candidate = i == 0 ? desired : desired + Random.insideUnitCircle * jitter;
            candidate = Clamp(candidate, clampHalfExtents);

            if (IsValid(candidate, towards, radius, requireLineOfSight))
            {
                result = candidate;
                return true;
            }
        }

        if (pullTowardIfBlocked && maxPull > 0f)
        {
            Vector2 toTarget = towards - desired;
            float length = toTarget.magnitude;
            if (length > 0.01f)
            {
                Vector2 dir = toTarget / length;
                float limit = Mathf.Min(length, maxPull);
                const float step = 0.75f;

                for (float s = step; s <= limit; s += step)
                {
                    Vector2 candidate = Clamp(desired + dir * s, clampHalfExtents);
                    if (IsValid(candidate, towards, radius, requireLineOfSight))
                    {
                        result = candidate;
                        return true;
                    }
                }
            }
        }

        result = desired;
        return false;
    }

    private static bool IsValid(Vector2 candidate, Vector2 towards, float radius, bool requireLineOfSight)
    {
        if (!IsFree(candidate, radius))
        {
            return false;
        }

        return !requireLineOfSight || HasLineOfSight(towards, candidate);
    }

    private static Vector2 Clamp(Vector2 point, Vector2 half)
    {
        if (half.x > 0f)
        {
            point.x = Mathf.Clamp(point.x, -half.x, half.x);
        }

        if (half.y > 0f)
        {
            point.y = Mathf.Clamp(point.y, -half.y, half.y);
        }

        return point;
    }
}