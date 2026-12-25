using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class PavilionRoofFade : MonoBehaviour
{
    [Serializable]
    private struct RoofMaterial
    {
        public int slot;
        public Material transparentMaterial;
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] private CapsuleCollider player;
    [SerializeField] private Bounds interior = new Bounds(new Vector3(0f, 2.45f, 0f), new Vector3(6.45f, 4.2f, 6.45f));
    [SerializeField, Range(0.05f, 0.95f)] private float indoorOpacity = 0.3f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.25f;
    [SerializeField] private RoofMaterial[] roofMaterials = Array.Empty<RoofMaterial>();

    private MeshRenderer pavilionRenderer;
    private Material[] exteriorMaterials;
    private Material[] fadedMaterials;
    private Material[] roofInstances;
    private float opacity = 1f;

    private void OnEnable()
    {
        pavilionRenderer = GetComponent<MeshRenderer>();
        exteriorMaterials = pavilionRenderer.sharedMaterials;
        fadedMaterials = (Material[])exteriorMaterials.Clone();
        roofInstances = new Material[roofMaterials.Length];
        for (int i = 0; i < roofMaterials.Length; i++)
        {
            RoofMaterial roof = roofMaterials[i];
            var instance = new Material(roof.transparentMaterial) { hideFlags = HideFlags.DontSave };
            roofInstances[i] = instance;
            fadedMaterials[roof.slot] = instance;
        }

        opacity = 1f;
        SetOpacity(TargetOpacity());
    }

    private void LateUpdate()
    {
        float step = (1f - indoorOpacity) * Time.deltaTime / fadeDuration;
        SetOpacity(Mathf.MoveTowards(opacity, TargetOpacity(), step));
    }

    private float TargetOpacity()
    {
        if (player != null && player.enabled && player.gameObject.activeInHierarchy &&
            interior.Contains(transform.InverseTransformPoint(player.bounds.center)))
            return indoorOpacity;

        return 1f;
    }

    private void SetOpacity(float next)
    {
        if (opacity == next)
            return;

        foreach (Material material in roofInstances)
        {
            Color color = material.GetColor(BaseColor);
            color.a = next;
            material.SetColor(BaseColor, color);
        }

        if ((opacity < 1f) != (next < 1f))
            pavilionRenderer.sharedMaterials = next < 1f ? fadedMaterials : exteriorMaterials;

        opacity = next;
    }

    private void OnDisable()
    {
        if (pavilionRenderer != null && opacity < 1f)
            pavilionRenderer.sharedMaterials = exteriorMaterials;

        if (roofInstances != null)
        {
            foreach (Material material in roofInstances)
                Destroy(material);
        }
        roofInstances = null;
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 matrix = Gizmos.matrix;
        Color color = Gizmos.color;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(interior.center, interior.size);
        Gizmos.matrix = matrix;
        Gizmos.color = color;
    }
}
