using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[ExecuteAlways]
[AddComponentMenu("Kaoru/HUD Moon")]
public sealed class HudMoonGraphic : RawImage
{
    internal const int MinPixelResolution = 12;
    internal const int MaxPixelResolution = 128;
    private const float ViewPadding = 1.03f;
    private static readonly int MoonProjection = Shader.PropertyToID("_MoonProjection");
    private static readonly int SunDirection = Shader.PropertyToID("_SunDirection");
    private static readonly int BloodMoon = Shader.PropertyToID("_BloodMoon");

    [SerializeField] private Mesh sphere;
    [SerializeField] private Material lunarMaterial;

    private RenderTexture target;
    private CommandBuffer commands;
    private MaterialPropertyBlock properties;
    private float renderedAngle = float.NaN;
    private bool renderedBloodMoon;
    private float phaseStartAngle;
    private float phaseTargetAngle = float.NaN;
    private float phaseDuration;
    private double phaseStartedAt;

    public override Texture mainTexture => target ? target : base.mainTexture;

    protected override void OnEnable()
    {
        base.OnEnable();
        var manager = GetComponentInParent<GameUIManager>();
        if (manager)
            manager.RefreshMoon();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        commands?.Release();
        commands = null;
        renderedAngle = float.NaN;
        phaseTargetAngle = float.NaN;
        ReleaseTarget();
    }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        if (!target || !target.IsCreated())
        {
            vertices.Clear();
            return;
        }

        base.OnPopulateMesh(vertices);
    }

    internal void RenderPhase(GameUIManager.MoonPhase phase, bool bloodMoon, float transitionSeconds, int pixelResolution)
    {
        if (!isActiveAndEnabled || !sphere || !lunarMaterial ||
            SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            return;

        // The eight Inspector values are spaced 45 degrees apart in the lunar orbit.
        float angle = EvaluatePhaseAngle((int)phase * 45f, transitionSeconds, Time.unscaledTimeAsDouble);
        int resolution = Mathf.Clamp(pixelResolution, MinPixelResolution, MaxPixelResolution);
        bool hasSurface = target && target.IsCreated() && target.width == resolution;

        if (hasSurface && renderedAngle == angle && renderedBloodMoon == bloodMoon)
            return;

        if (!hasSurface && !CreateTarget(resolution))
            return;

        DrawSphere(angle, bloodMoon);
        renderedAngle = angle;
        renderedBloodMoon = bloodMoon;
    }

    private float EvaluatePhaseAngle(float targetAngle, float transitionSeconds, double now)
    {
        if (!float.IsFinite(phaseTargetAngle) || !float.IsFinite(transitionSeconds) || transitionSeconds <= 0f)
        {
            phaseTargetAngle = targetAngle;
            phaseDuration = 0f;
            return targetAngle;
        }

        if (targetAngle != phaseTargetAngle)
        {
            phaseStartAngle = SamplePhaseAngle(now);
            phaseTargetAngle = targetAngle;
            phaseDuration = transitionSeconds;
            phaseStartedAt = now;
        }

        return SamplePhaseAngle(now);
    }

    private float SamplePhaseAngle(double now)
    {
        if (phaseDuration <= 0f)
            return phaseTargetAngle;

        float progress = (float)((now - phaseStartedAt) / phaseDuration);
        if (progress >= 1f)
            return phaseTargetAngle;

        return Mathf.LerpAngle(phaseStartAngle, phaseTargetAngle, Mathf.SmoothStep(0f, 1f, progress));
    }

    private bool CreateTarget(int resolution)
    {
        if (target && target.width != resolution)
            ReleaseTarget();

        if (!target)
        {
            // The world pixel camera also enlarges a low-resolution target using point sampling.
            target = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32)
            {
                name = "HUD Moon",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        if (!target.Create())
            return false;

        SetVerticesDirty();
        SetMaterialDirty();
        return true;
    }

    private void ReleaseTarget()
    {
        if (!target)
            return;

        target.Release();
        if (Application.IsPlaying(gameObject))
            Destroy(target);
        else
            DestroyImmediate(target);
        target = null;
    }

    private void DrawSphere(float angle, bool bloodMoon)
    {
        // The fixed orthographic view faces the positive Z hemisphere of the mesh.
        float radius = sphere.bounds.extents.x;
        float viewRadius = radius * ViewPadding;
        Matrix4x4 projection = Matrix4x4.Ortho(-viewRadius, viewRadius, -viewRadius, viewRadius, radius, radius * 5f);
        Matrix4x4 view = Matrix4x4.Translate(-sphere.bounds.center + new Vector3(0f, 0f, -3f * radius));
        float radians = angle * Mathf.Deg2Rad;
        float side = Mathf.Sin(radians);
        var sunlight = new Vector3(side, side * 0.18f, -Mathf.Cos(radians)).normalized;

        properties ??= new MaterialPropertyBlock();
        properties.SetMatrix(MoonProjection, GL.GetGPUProjectionMatrix(projection, true) * view);
        properties.SetVector(SunDirection, sunlight);
        properties.SetFloat(BloodMoon, bloodMoon ? 1f : 0f);

        commands ??= new CommandBuffer { name = "Render HUD Moon" };
        commands.Clear();
        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(true, true, Color.clear);
        commands.DrawMesh(sphere, Matrix4x4.identity, lunarMaterial, 0, 0, properties);

        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.ExecuteCommandBuffer(commands);
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }
}
