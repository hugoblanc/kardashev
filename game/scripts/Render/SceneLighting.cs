using Godot;

namespace Kardashev.Client.Render;

/// <summary>
/// Sky, ambient light, tone mapping and sun of a match. Shared with the model gallery, so models are judged
/// under exactly the in-game light.
/// </summary>
public static class SceneLighting
{
    public static void AddTo(Node parent)
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.32f, 0.52f, 0.78f),
            SkyHorizonColor = new Color(0.72f, 0.80f, 0.86f),
            GroundBottomColor = new Color(0.12f, 0.14f, 0.16f),
            GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f),
            SunAngleMax = 30f,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.8f,
            AmbientLightEnergy = 0.85f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.0f,
            TonemapWhite = 6f,
            GlowEnabled = true,
            GlowIntensity = 0.55f,
            GlowBloom = 0.04f,
            GlowHdrThreshold = 1.1f,
            SsaoEnabled = true,
            SsaoRadius = 1.2f,
            SsaoIntensity = 1.6f,
            FogEnabled = true,
            FogLightColor = new Color(0.70f, 0.78f, 0.86f),
            FogDensity = 0.0012f,
            FogSkyAffect = 0.3f,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.08f,
            AdjustmentContrast = 1.04f,
        };
        if (OS.GetEnvironment("KD_NOFOG") == "1") env.FogEnabled = false;
        parent.AddChild(new WorldEnvironment { Environment = env });

        var sun = new DirectionalLight3D
        {
            Name = "Sun",
            LightColor = new Color(1f, 0.95f, 0.86f),
            LightEnergy = 1.35f,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 90f,
            RotationDegrees = new Vector3(-52, -35, 0),
        };
        parent.AddChild(sun);
    }
}
