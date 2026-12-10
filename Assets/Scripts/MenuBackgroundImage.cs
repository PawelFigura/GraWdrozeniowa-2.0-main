using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

public sealed class MenuBackgroundImage : Image
{
    [Serializable]
    private sealed class BeatMap
    {
        public string clip = string.Empty;
        public int[] beatsMs = Array.Empty<int>();
    }

    [SerializeField, Min(1.02f)] private float zoom = 1.12f;
    [SerializeField] private TextAsset menuBeatMap;

    private const float CycleMs = 2400f;
    private AudioSource music;
    private BeatMap beats;
    private float pulse;

    public void FollowMusic(AudioSource source)
    {
        music = source;
        beats = menuBeatMap != null ? JsonUtility.FromJson<BeatMap>(menuBeatMap.text) : null;
        if (beats == null || beats.beatsMs == null || source == null || source.clip == null)
            return;

        var accents = new List<int>();
        float nextAllowed = 0f;
        float lastStart = source.clip.length * 1000f - CycleMs;
        foreach (int cue in beats.beatsMs)
        {
            if (cue < nextAllowed || cue > lastStart) continue;
            accents.Add(cue);
            nextAllowed = cue + CycleMs;
        }
        beats.beatsMs = accents.ToArray();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || overrideSprite == null)
        {
            return;
        }

        float next = 0f;
        if (music != null && music.isPlaying && music.clip != null && beats != null &&
            music.clip.name == beats.clip && beats.beatsMs != null && beats.beatsMs.Length > 0)
        {
            double playbackMs = music.timeSamples * 1000.0 / music.clip.frequency;
            next = PulseAt(beats.beatsMs, playbackMs);
        }

        if (Mathf.Approximately(next, pulse))
        {
            return;
        }

        pulse = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        base.OnPopulateMesh(mesh);

        Sprite artwork = overrideSprite;
        Rect drawingArea = GetPixelAdjustedRect();
        if (artwork == null || drawingArea.height <= 0f || drawingArea.width <= 0f)
        {
            return;
        }

        Vector4 spriteUV = DataUtility.GetOuterUV(artwork);
        float uSpan = spriteUV.z - spriteUV.x;
        float vSpan = spriteUV.w - spriteUV.y;
        if (uSpan <= 0f || vSpan <= 0f)
        {
            return;
        }

        Rect crop = CalculateCrop(drawingArea.size, artwork.rect.size, zoom + pulse * 0.018f);
        UIVertex vertex = default;
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            float x = (vertex.uv0.x - spriteUV.x) / uSpan;
            float y = (vertex.uv0.y - spriteUV.y) / vSpan;
            vertex.uv0.x = spriteUV.x + (crop.xMin + x * crop.width) * uSpan;
            vertex.uv0.y = spriteUV.y + (crop.yMin + y * crop.height) * vSpan;
            mesh.SetUIVertex(vertex, i);
        }
    }

    private static float PulseAt(int[] beatsMs, double playbackMs)
    {
        int index = Array.BinarySearch(beatsMs, (int)playbackMs);
        if (index < 0)
        {
            index = ~index - 1;
        }
        if (index < 0)
        {
            return 0f;
        }

        float ageMs = (float)(playbackMs - beatsMs[index]);
        float phase = Mathf.Clamp01(ageMs / CycleMs);
        return .5f - .5f * Mathf.Cos(phase * 2f * Mathf.PI);
    }

    private static Rect CalculateCrop(Vector2 viewport, Vector2 artwork, float requestedZoom)
    {
        float aspectRatio = (viewport.x / viewport.y) / (artwork.x / artwork.y);
        float scale = Mathf.Max(1.02f, requestedZoom);
        var visible = new Vector2(Mathf.Min(1f, aspectRatio), Mathf.Min(1f, 1f / aspectRatio)) / scale;
        return new Rect((Vector2.one - visible) * 0.5f, visible);
    }
}
