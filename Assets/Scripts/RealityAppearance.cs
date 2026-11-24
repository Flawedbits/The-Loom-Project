using UnityEngine;

[DisallowMultipleComponent]
public class RealityAppearance : MonoBehaviour
{
    [SerializeField] private GameObject[] realityAVisuals = new GameObject[0];
    [SerializeField] private GameObject[] realityBVisuals = new GameObject[0];
    [SerializeField] private RendererMaterialSet[] rendererMaterials = new RendererMaterialSet[0];

    private Renderer targetRenderer;

    public bool HasConfiguredAppearance
    {
        get
        {
            if (HasAssignedVisual(realityAVisuals) || HasAssignedVisual(realityBVisuals))
            {
                return true;
            }

            if (rendererMaterials == null || GetComponent<Renderer>() == null)
            {
                return false;
            }

            foreach (RendererMaterialSet materialSet in rendererMaterials)
            {
                if (materialSet != null &&
                    ((materialSet.realityAMaterials != null && materialSet.realityAMaterials.Length > 0) ||
                     (materialSet.realityBMaterials != null && materialSet.realityBMaterials.Length > 0) ||
                     materialSet.overrideAlbedoColor))
                {
                    return true;
                }
            }

            return false;
        }
    }

    [System.Serializable]
    private class RendererMaterialSet
    {
        public Material[] realityAMaterials = new Material[0];
        public Material[] realityBMaterials = new Material[0];
        public bool overrideAlbedoColor;
        public Color realityAAlbedo = Color.white;
        public Color realityBAlbedo = Color.white;

        [System.NonSerialized] public Material[] originalMaterials;
        [System.NonSerialized] public MaterialPropertyBlock propertyBlock;
    }

    private void Awake()
    {
        targetRenderer = GetComponent<Renderer>();
        if (rendererMaterials == null)
        {
            return;
        }

        bool hasRendererMaterialSettings = false;

        foreach (RendererMaterialSet materialSet in rendererMaterials)
        {
            if (materialSet == null)
            {
                continue;
            }

            if ((materialSet.realityAMaterials != null && materialSet.realityAMaterials.Length > 0) ||
                (materialSet.realityBMaterials != null && materialSet.realityBMaterials.Length > 0) ||
                materialSet.overrideAlbedoColor)
            {
                hasRendererMaterialSettings = true;
            }

            if (targetRenderer != null)
            {
                materialSet.originalMaterials = targetRenderer.sharedMaterials;
                materialSet.propertyBlock = new MaterialPropertyBlock();
            }
        }

        if (hasRendererMaterialSettings && targetRenderer == null)
        {
            Debug.LogError(
                "RealityAppearance has renderer materials configured, but this GameObject has no Renderer component.",
                this);
        }
    }

    private void OnEnable()
    {
        QuantumGoggles.RealityChanged += ApplyAppearance;
        ApplyAppearance(QuantumGoggles.IsRealityBActive);
    }

    private void OnDisable()
    {
        QuantumGoggles.RealityChanged -= ApplyAppearance;
    }

    private void ApplyAppearance(bool realityBActive)
    {
        SetVisuals(realityAVisuals, !realityBActive);
        SetVisuals(realityBVisuals, realityBActive);

        if (rendererMaterials == null)
        {
            return;
        }

        foreach (RendererMaterialSet materialSet in rendererMaterials)
        {
            if (materialSet == null || targetRenderer == null)
            {
                continue;
            }

            Material[] selectedMaterials = realityBActive
                ? materialSet.realityBMaterials
                : materialSet.realityAMaterials;
            if (selectedMaterials == null || selectedMaterials.Length == 0)
            {
                selectedMaterials = materialSet.originalMaterials;
            }

            if (selectedMaterials != null)
            {
                targetRenderer.sharedMaterials = selectedMaterials;
            }

            if (materialSet.overrideAlbedoColor)
            {
                if (materialSet.propertyBlock == null)
                {
                    materialSet.propertyBlock = new MaterialPropertyBlock();
                }

                materialSet.propertyBlock.Clear();
                Color albedo = realityBActive
                    ? materialSet.realityBAlbedo
                    : materialSet.realityAAlbedo;
                materialSet.propertyBlock.SetColor("_BaseColor", albedo);
                materialSet.propertyBlock.SetColor("_Color", albedo);
                targetRenderer.SetPropertyBlock(materialSet.propertyBlock);
            }
            else
            {
                targetRenderer.SetPropertyBlock(null);
            }
        }
    }

    private static void SetVisuals(GameObject[] visuals, bool active)
    {
        foreach (GameObject visual in visuals)
        {
            if (visual != null && visual.activeSelf != active)
            {
                visual.SetActive(active);
            }
        }
    }

    private static bool HasAssignedVisual(GameObject[] visuals)
    {
        if (visuals == null)
        {
            return false;
        }

        foreach (GameObject visual in visuals)
        {
            if (visual != null)
            {
                return true;
            }
        }

        return false;
    }
}
