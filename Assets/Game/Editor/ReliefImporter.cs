// Build physical material channels at import time. The original colour maps
// stay untouched and the player does no per-pixel CPU work or runtime baking.
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

[ScriptedImporter(4, "tombstone")]
public sealed class ReliefImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext context)
    {
        string name = Path.GetFileNameWithoutExtension(context.assetPath);
        string input = "Assets/Resources/Textures/" + name + ".png";
        context.DependsOnSourceAsset(input);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(input)))
                throw new InvalidDataException(input);
            bool stone = name == "Registry" || name == "BlueFaience" || name == "Aswan";
            bool wrap = stone || name == "Nut" || name == "Marsh" || name == "Uraei";
            // Unity needs a power-of-two surface for compressed mip chains.
            // Sample texel centres in normalized coordinates to keep matching
            // UVs on a rectangular source, including both sliding leaves.
            int w = Mathf.Clamp(Mathf.ClosestPowerOfTwo(source.width), 4, 2048);
            int h = Mathf.Clamp(Mathf.ClosestPowerOfTwo(source.height), 4, 2048);
            source.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            float[] relief = new float[w * h];
            Color32[] masks = new Color32[w * h], normal = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / h;
                for (int x = 0; x < w; x++)
                {
                    Color32 p = source.GetPixelBilinear((x + .5f) / w, v);
                    float light = (.28f * p.r + .6f * p.g + .12f * p.b) / 255;
                    float gold = Mathf.InverseLerp(stone ? 206 : 124, 250, p.r) *
                        Mathf.InverseLerp(28, 117, p.r - p.b) * Mathf.InverseLerp(45, 130, p.g);
                    float glaze = Mathf.InverseLerp(12, 87, p.b - p.r);
                    float mineral = Mathf.InverseLerp(.08f, .58f, light);
                    float polish = (stone ? .26f : .31f) + gold * .36f + glaze * .22f + light * .09f;
                    int i = y * w + x;
                    // Suppress the deepest black and brightest painted specks,
                    // keep the broad chisel marks and the lip of the gilding.
                    relief[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.09f, .76f, light)) + .23f * gold;
                    masks[i] = new Color32(Byte(gold * .79f), Byte(.61f + .39f * mineral), 255, Byte(polish));
                }
            }
            float At(int x, int y) => relief[(wrap ? (x + w) % w : Mathf.Clamp(x, 0, w-1)) +
                w * (wrap ? (y + h) % h : Mathf.Clamp(y, 0, h-1))];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = At(x-2,y) - At(x+2,y) + .55f * (At(x-1,y) - At(x+1,y));
                    float dy = At(x,y-2) - At(x,y+2) + .55f * (At(x,y-1) - At(x,y+1));
                    Vector3 n = new Vector3(dx, dy, stone ? 1.68f : 2.5f).normalized;
                    normal[y*w+x] = new Color32(Byte(.5f*n.x + .5f), Byte(.5f*n.y + .5f), Byte(n.z), 255);
                }
            Texture2D Bake(string channel, Color32[] pixels, TextureFormat format)
            {
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
                {
                    name = name + "-" + channel, anisoLevel = 8, filterMode = FilterMode.Trilinear,
                    wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp
                };
                texture.SetPixels32(pixels);
                texture.Apply(true);
                EditorUtility.CompressTexture(texture, format, TextureCompressionQuality.Normal);
                if (texture.format != format)
                    throw new InvalidDataException("Failed to compress " + name + " " + channel);
                texture.Apply(false, true);
                context.AddObjectToAsset(channel, texture);
                return texture;
            }
            var primary = Bake("normal", normal, TextureFormat.BC5);
            Bake("mask", masks, TextureFormat.BC7);
            context.SetMainObject(primary);
        }
        finally { DestroyImmediate(source); }
    }

    static byte Byte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255);
}
