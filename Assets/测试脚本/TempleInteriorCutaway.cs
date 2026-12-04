using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Kaoru/Temple Interior Cutaway")]
public sealed class TempleInteriorCutaway : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private enum ViewState
    {
        Exterior,
        Fading,
        Interior
    }

    [Serializable]
    private sealed class RoofSection
    {
        public MeshFilter filter;
        public Mesh interiorMesh;
        public MeshRenderer transitionRenderer;

        [NonSerialized] public Mesh exteriorMesh;
    }

    [Serializable]
    private sealed class WallSection
    {
        public Renderer renderer;
        public Material[] interiorMaterials;
    }

    private sealed class FadeSurface
    {
        private readonly Renderer renderer;
        private readonly Material[] exterior;
        private readonly Material[] fading;
        private readonly Material[] interior;
        private readonly bool hideIndoors;
        private readonly bool originallyHidden;

        public FadeSurface(Renderer renderer, Material[] fading, Material[] interior, bool hideIndoors)
        {
            this.renderer = renderer;
            this.fading = fading;
            this.interior = interior;
            this.hideIndoors = hideIndoors;
            exterior = renderer.sharedMaterials;
            originallyHidden = renderer.forceRenderingOff;
        }

        public void Apply(ViewState state)
        {
            if (renderer == null)
                return;

            renderer.forceRenderingOff = originallyHidden || (hideIndoors && state == ViewState.Interior);
            renderer.sharedMaterials = state switch
            {
                ViewState.Fading => fading,
                ViewState.Interior => interior,
                _ => exterior
            };
        }
    }

    [SerializeField] private CapsuleCollider player;
    [SerializeField] private Vector3 roomSize = new Vector3(15.5f, 6f, 18.4f);
    [SerializeField, Min(0f)] private float exitMargin = 0.2f;
    [SerializeField, Min(0.1f)] private float approachDepth = 2.7f;
    [SerializeField] private float entranceCenter;
    [SerializeField, Min(0.1f)] private float entranceHalfWidth = 2.9f;
    [SerializeField] private RoofSection[] roofs = Array.Empty<RoofSection>();
    [SerializeField] private Renderer[] roofTrim = Array.Empty<Renderer>();
    [SerializeField] private Material[] roofTrimFadeMaterials = Array.Empty<Material>();
    [SerializeField] private WallSection[] walls = Array.Empty<WallSection>();

    private readonly List<FadeSurface> fadeSurfaces = new List<FadeSurface>();
    private readonly Dictionary<Material, Material> fadeMaterials = new Dictionary<Material, Material>();
    private ViewState state;
    private float fade;

    private void OnEnable()
    {
        foreach (RoofSection roof in roofs)
        {
            if (roof.filter != null)
                roof.exteriorMesh = roof.filter.sharedMesh;

            if (roof.transitionRenderer != null)
                PrepareSurface(roof.transitionRenderer, roof.transitionRenderer.sharedMaterials, true);
        }

        for (int i = 0; i < roofTrim.Length; i++)
        {
            if (roofTrim[i] == null)
                continue;

            Material[] materials = i < roofTrimFadeMaterials.Length && roofTrimFadeMaterials[i] != null
                ? new[] { roofTrimFadeMaterials[i] }
                : null;
            PrepareSurface(roofTrim[i], materials, true);
        }

        foreach (WallSection wall in walls)
        {
            if (wall.renderer != null)
                PrepareSurface(wall.renderer, wall.interiorMaterials, false);
        }

        fade = GetTargetFade();
        UpdateAppearance(fade);
    }

    private void PrepareSurface(Renderer renderer, Material[] interior, bool hideIndoors)
    {
        Material[] exterior = renderer.sharedMaterials;
        if (interior == null || interior.Length != exterior.Length)
        {
            if (hideIndoors)
                fadeSurfaces.Add(new FadeSurface(renderer, exterior, exterior, true));
            return;
        }

        var fading = new Material[interior.Length];
        for (int slot = 0; slot < fading.Length; slot++)
        {
            Material template = interior[slot];
            if (template == null || !template.HasProperty(BaseColor))
            {
                fading[slot] = template;
                continue;
            }

            if (!fadeMaterials.TryGetValue(template, out Material copy))
            {
                copy = new Material(template) { hideFlags = HideFlags.DontSave };
                fadeMaterials.Add(template, copy);
            }
            fading[slot] = copy;
        }

        fadeSurfaces.Add(new FadeSurface(renderer, fading, interior, hideIndoors));
    }

    private void LateUpdate()
    {
        // Position sets opacity. The rate limit only softens sudden moves such as teleports.
        float next = Mathf.MoveTowards(fade, GetTargetFade(), 8f * Time.deltaTime);
        if (next == fade)
            return;

        fade = next;
        UpdateAppearance(fade);
    }

    private float GetTargetFade()
    {
        if (player == null || !player.enabled || !player.gameObject.activeInHierarchy)
            return 0f;

        Vector3 position = transform.InverseTransformPoint(player.transform.TransformPoint(player.center));
        Vector3 halfSize = roomSize * 0.5f;
        if (Mathf.Abs(position.y) > halfSize.y)
            return 0f;

        float depthFromEntrance = position.x + halfSize.x;
        float alongEntrance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-approachDepth, 0f, depthFromEntrance));
        float horizontalClearance = Mathf.Min(halfSize.x - position.x, halfSize.z - Mathf.Abs(position.z));
        if (horizontalClearance < 0f)
        {
            if (exitMargin <= 0f || horizontalClearance <= -exitMargin)
                return 0f;

            alongEntrance *= 1f + horizontalClearance / exitMargin;
        }

        if (depthFromEntrance < 0f)
        {
            float distanceAcrossEntrance = Mathf.Abs(position.z - entranceCenter);
            float doorwayWeight = Mathf.InverseLerp(entranceHalfWidth + 0.7f, entranceHalfWidth, distanceAcrossEntrance);
            alongEntrance *= Mathf.SmoothStep(0f, 1f, doorwayWeight);
        }

        return alongEntrance;
    }

    private void UpdateAppearance(float progress)
    {
        ViewState next = progress >= 1f ? ViewState.Interior
            : progress > 0f ? ViewState.Fading : ViewState.Exterior;
        if (next == ViewState.Fading)
        {
            foreach (var pair in fadeMaterials)
            {
                Color color = pair.Key.GetColor(BaseColor);
                color.a = Mathf.Lerp(1f, color.a, progress);
                pair.Value.SetColor(BaseColor, color);
            }
        }

        if (state != next)
            SetViewState(next);
    }

    private void SetViewState(ViewState next)
    {
        foreach (RoofSection roof in roofs)
        {
            if (roof.filter != null && roof.interiorMesh != null)
            {
                // Older scene instances can still switch at the interior line.
                bool cut = next == ViewState.Interior || (next == ViewState.Fading && roof.transitionRenderer != null);
                roof.filter.sharedMesh = cut ? roof.interiorMesh : roof.exteriorMesh;
            }
            if (roof.transitionRenderer != null)
                roof.transitionRenderer.enabled = next == ViewState.Fading;
        }

        foreach (FadeSurface surface in fadeSurfaces)
            surface.Apply(next);

        state = next;
    }

    private void OnDisable()
    {
        if (state != ViewState.Exterior)
            SetViewState(ViewState.Exterior);

        foreach (Material material in fadeMaterials.Values)
            Destroy(material);

        fadeMaterials.Clear();
        fadeSurfaces.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 matrix = Gizmos.matrix;
        Color color = Gizmos.color;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(Vector3.zero, roomSize);
        Gizmos.color = Color.yellow;
        float start = -0.5f * roomSize.x - approachDepth;
        Gizmos.DrawWireCube(new Vector3(start + 0.5f * approachDepth, 0f, entranceCenter),
            new Vector3(approachDepth, roomSize.y, 2f * entranceHalfWidth));
        Gizmos.color = color;
        Gizmos.matrix = matrix;
    }
}
