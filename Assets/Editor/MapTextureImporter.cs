using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

[ScriptedImporter(4, "maptexture")]
public sealed class MapTextureImporter : ScriptedImporter
{
    private const int Scale = 2;

    public override void OnImportAsset(AssetImportContext context)
    {
        string sourceGuid = File.ReadAllText(context.assetPath).Trim();
        string sourcePath = AssetDatabase.GUIDToAssetPath(sourceGuid);
        if (AssetImporter.GetAtPath(sourcePath) is not TextureImporter sourceImporter)
        {
            context.LogImportError("The map texture must reference the GUID of a source PNG.");
            return;
        }

        context.DependsOnSourceAsset(sourcePath);
        Color[] original;
        int sourceWidth;
        int sourceHeight;
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!source.LoadImage(File.ReadAllBytes(sourcePath)))
            {
                context.LogImportError("Could not decode the source map.");
                return;
            }

            sourceWidth = source.width;
            sourceHeight = source.height;
            original = source.GetPixels();
        }
        finally
        {
            DestroyImmediate(source);
        }

        string mapName = Path.GetFileNameWithoutExtension(context.assetPath);
        var texture = new Texture2D(sourceWidth * Scale, sourceHeight * Scale, TextureFormat.RGBA32, false)
        {
            name = mapName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels(Resample(original, sourceWidth, sourceHeight));
        texture.Apply();

        if (context.selectedBuildTarget == BuildTarget.Android || context.selectedBuildTarget == BuildTarget.iOS)
        {
            EditorUtility.CompressTexture(texture, TextureFormat.ASTC_6x6, TextureCompressionQuality.Best);
        }
        else if (BuildPipeline.GetBuildTargetGroup(context.selectedBuildTarget) == BuildTargetGroup.Standalone)
        {
            EditorUtility.CompressTexture(texture, TextureFormat.BC7, TextureCompressionQuality.Best);
        }

        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), sourceImporter.spritePixelsPerUnit * Scale, 0, SpriteMeshType.FullRect);
        sprite.name = mapName;
        context.AddObjectToAsset("texture", texture);
        context.AddObjectToAsset("map-sprite", sprite);
        context.SetMainObject(sprite);
    }

    private static Color[] Resample(Color[] source, int width, int height)
    {
        int outputWidth = width * Scale;
        int outputHeight = height * Scale;
        var horizontal = new Color[outputWidth * height];
        var output = new Color[outputWidth * outputHeight];

        for (int x = 0; x < outputWidth; x++)
        {
            float position = (x + 0.5f) / Scale - 0.5f;
            int center = Mathf.FloorToInt(position);
            float fraction = position - center;
            int a = Mathf.Clamp(center - 1, 0, width - 1);
            int b = Mathf.Clamp(center, 0, width - 1);
            int c = Mathf.Clamp(center + 1, 0, width - 1);
            int d = Mathf.Clamp(center + 2, 0, width - 1);
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                horizontal[y * outputWidth + x] = Cubic(source[row + a], source[row + b],
                    source[row + c], source[row + d], fraction);
            }
        }

        for (int y = 0; y < outputHeight; y++)
        {
            float position = (y + 0.5f) / Scale - 0.5f;
            int center = Mathf.FloorToInt(position);
            float fraction = position - center;
            int a = Mathf.Clamp(center - 1, 0, height - 1) * outputWidth;
            int b = Mathf.Clamp(center, 0, height - 1) * outputWidth;
            int c = Mathf.Clamp(center + 1, 0, height - 1) * outputWidth;
            int d = Mathf.Clamp(center + 2, 0, height - 1) * outputWidth;
            for (int x = 0; x < outputWidth; x++)
            {
                output[y * outputWidth + x] = Cubic(horizontal[a + x], horizontal[b + x],
                    horizontal[c + x], horizontal[d + x], fraction);
            }
        }

        return output;
    }

    private static Color Cubic(Color a, Color b, Color c, Color d, float t)
    {
        Color result = b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d +
            t * (3f * (b - c) + d - a)));
        for (int channel = 0; channel < 4; channel++)
        {
            result[channel] = Mathf.Clamp(result[channel], Mathf.Min(b[channel], c[channel]),
                Mathf.Max(b[channel], c[channel]));
        }

        return result;
    }
}
