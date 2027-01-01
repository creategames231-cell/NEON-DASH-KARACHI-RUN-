using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Sixth part of the Karachi builder: sky, clouds, smoke and dust. The pictures come from Blender/sky_kit.py.</summary>
    public static partial class KarachiBuilder
    {
        static Texture2D AirTexture(string name, bool colour, bool mips, int size, TextureWrapMode v, int phone)
        {
            string path = Tex + name + ".png"; if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path); var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var on = imp.GetPlatformTextureSettings("Android");
            if (imp.sRGBTexture != colour || imp.mipmapEnabled != mips || imp.maxTextureSize != size || imp.wrapModeV != v || on.maxTextureSize != phone || !on.overridden)
            {
                imp.sRGBTexture = colour; imp.mipmapEnabled = mips; imp.maxTextureSize = size; imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = v; imp.alphaIsTransparency = false; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                on.overridden = true; on.maxTextureSize = phone; on.format = TextureImporterFormat.ASTC_6x6; imp.SetPlatformTextureSettings(on); imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material SkyMaterial()
        {
            var m = Asset(Mats + "KarachiSky.mat", () => new Material(Shader.Find("NeonDash/Sky"))); m.shader = Shader.Find("NeonDash/Sky"); m.SetVector("_Tint", Vector4.one); m.SetFloat("_Grey", 0f); m.SetFloat("_Clear", 1f);
            m.SetColor("_Horizon", Haze); m.SetColor("_Middle", Hex(0xA9CBE3)); m.SetColor("_Top", SkyBlue); m.SetTexture("_City", AirTexture("Skyline", true, true, 4096, TextureWrapMode.Clamp, 2048)); EditorUtility.SetDirty(m); return m;
        }

        static Material SmokeMaterial()
        {
            var m = Asset(Mats + "Smoke.mat", () => new Material(Shader.Find("NeonDash/Smoke"))); m.shader = Shader.Find("NeonDash/Smoke"); m.SetTexture("_BaseMap", AirTexture("Puffs", true, true, 512, TextureWrapMode.Clamp, 256)); EditorUtility.SetDirty(m); return m;
        }

        static void BuildAir(RunnerMotor motor, GameFlow flow, ObstacleField field, WeatherDirector weather, WeatherView view)
        {
            var go = new GameObject("Street Air");
            Wire(go.AddComponent<Atmosphere>(), ("motor", motor), ("view", view), ("noise", AirTexture("CloudNoise", false, true, 512, TextureWrapMode.Repeat, 512)));
            ParticleSystem Cloud(string name, int max, float from, float fade)
            {
                var p = Particles(name, go.transform, Vector3.zero, 1f, 0f, 1f, 1f, 0f, Color.white, true, max); var grow = p.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, 2.4f), new Keyframe(1f, 1.5f, 0.5f, 0f)));
                var sheet = p.textureSheetAnimation; sheet.enabled = true; sheet.numTilesX = sheet.numTilesY = 2; sheet.animation = ParticleSystemAnimationType.WholeSheet; sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f); sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                var slow = p.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 0.6f; slow.dampen = 0.06f; var turn = p.rotationOverLifetime; turn.enabled = false;
                var c = p.colorOverLifetime; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(fade, 0.5f), new GradientAlphaKey(0f, 1f) }); c.color = g;
                var r = p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = SmokeMaterial(); r.sortMode = ParticleSystemSortMode.Distance; r.maxParticleSize = 0.35f; return p;
            }
            var specks = Particles("Specks", go.transform, Vector3.zero, 1f, 0f, 1f, 1f, 0f, Color.white, true, 60); specks.GetComponent<ParticleSystemRenderer>().sharedMaterial = Drops();
            Wire(go.AddComponent<StreetAir>(), ("motor", motor), ("flow", flow), ("obstacles", field), ("weather", weather), ("smoke", Cloud("Smoke", 180, 0.25f, 0.5f)), ("dust", Cloud("Dust", 120, 0.35f, 0.45f)), ("specks", specks));
        }
    }
}
