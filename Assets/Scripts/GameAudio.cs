using UnityEngine;

public static class GameAudio
{
    private static AudioClip pickupClip;

    public static void PlayPickup(AudioSource source, float volume)
    {
        if (source == null || volume <= 0f)
        {
            return;
        }

        if (pickupClip == null)
        {
            const int sampleRate = 24000;
            float[] samples = new float[2880];
            float phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / (samples.Length - 1);
                float frequency = t < 0.4f ? 660f : 990f;
                phase += 2f * Mathf.PI * frequency / sampleRate;
                float envelope = Mathf.Min(1f, t * 32f) * (1f - t) * (1f - t);
                samples[i] = Mathf.Sin(phase) * envelope * 0.4f;
            }

            pickupClip = AudioClip.Create("Experience pickup", samples.Length, 1, sampleRate, false);
            pickupClip.SetData(samples, 0);
        }

        source.PlayOneShot(pickupClip, Mathf.Clamp01(volume));
    }
}
