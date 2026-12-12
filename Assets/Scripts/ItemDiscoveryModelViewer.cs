using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>Renders a discoverable item's 3D model into the splash UI through an isolated camera.</summary>
public sealed class ItemDiscoveryModelViewer : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private const int PreviewLayer = 31;
    private const float StageY = -10000f;

    [SerializeField] private int textureResolution = 512;
    [SerializeField] private float orthographicSize = 6.4f;
    [SerializeField, Range(0f, 0.25f)] private float previewWindowExpansion = 0.10f;
    [SerializeField] private float returnSpeed = 8f;

    private Camera previewCamera;
    private RenderTexture renderTexture;
    private RawImage output;
    private Image fallbackImage;
    private Transform stage;
    private GameObject modelInstance;
    private Quaternion baseRotation;
    private float fitScale = 1f;
    private float yaw;
    private float pitch;
    private bool dragging;
    private Vector2 lastPointer;

    public void Show(GameObject source, Vector3 modelRotation, Image spriteFallback)
    {
        if (source == null) return;
        EnsureSetup(spriteFallback);
        ClearInstance();

        fallbackImage = spriteFallback;
        if (fallbackImage != null) fallbackImage.enabled = false;
        output.enabled = true;
        previewCamera.enabled = true;

        baseRotation = Quaternion.Euler(modelRotation + new Vector3(8f, -12f, 0f));
        yaw = 0f;
        pitch = 0f;
        dragging = false;

        modelInstance = Instantiate(source, stage.position, baseRotation, stage);
        modelInstance.name = source.name + " (Discovery Preview)";
        DisableGameplayComponents(modelInstance);
        DisableDistanceCulling(modelInstance);
        SetLayerRecursively(modelInstance.transform, PreviewLayer);
        CenterAndFitModel();
    }

    public void Hide()
    {
        dragging = false;
        if (previewCamera != null) previewCamera.enabled = false;
        if (output != null) output.enabled = false;
        if (fallbackImage != null) fallbackImage.enabled = fallbackImage.sprite != null;
        ClearInstance();
    }

    private void EnsureSetup(Image spriteFallback)
    {
        if (renderTexture == null)
        {
            int size = Mathf.Clamp(textureResolution, 128, 2048);
            renderTexture = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32)
            {
                name = "Item Discovery Preview RT",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false
            };
            renderTexture.Create();
        }

                if (output == null)
        {
            if (spriteFallback == null)
                throw new System.InvalidOperationException("Assign the discovery item's Image component so the 3D preview has a UI slot.");

            Transform previewTransform = spriteFallback.transform.Find("ItemDiscovery3DPreview");
            if (previewTransform == null)
            {
                GameObject previewObject = new GameObject("ItemDiscovery3DPreview", typeof(RectTransform), typeof(RawImage));
                previewTransform = previewObject.transform;
                previewTransform.SetParent(spriteFallback.transform, false);
                RectTransform previewRect = (RectTransform)previewTransform;
                previewRect.anchorMin = Vector2.zero;
                previewRect.anchorMax = Vector2.one;
                previewRect.offsetMin = Vector2.zero;
                previewRect.offsetMax = Vector2.zero;
                previewRect.localScale = Vector3.one;
                previewRect.localRotation = Quaternion.identity;
            }

            output = previewTransform.GetComponent<RawImage>();
            if (output == null) output = previewTransform.gameObject.AddComponent<RawImage>();
        }

        output.texture = renderTexture;
        ExpandPreviewWindow();
        output.color = Color.white;
        output.raycastTarget = true;
        output.enabled = false;
fallbackImage = spriteFallback;

        if (previewCamera == null)
        {
            GameObject cameraObject = new GameObject("Item Discovery Preview Camera");
                            cameraObject.transform.position = new Vector3(0f, StageY, -3f);
            cameraObject.transform.rotation = Quaternion.identity;
            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.enabled = false;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = orthographicSize;
            previewCamera.aspect = 1f;
            previewCamera.nearClipPlane = 0.05f;
            previewCamera.farClipPlane = 20f;
            // Zero means no per-layer distance culling for the preview camera.
            previewCamera.layerCullDistances = new float[32];
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.targetTexture = renderTexture;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = false;
            previewCamera.useOcclusionCulling = false;
            previewCamera.renderingPath = RenderingPath.Forward;
            previewCamera.depth = -100f;
            previewCamera.transform.SetParent(transform, true);

            stage = new GameObject("Item Discovery Preview Stage").transform;
            stage.position = new Vector3(0f, StageY, 0f);
            stage.SetParent(transform, true);

            GameObject lightObject = new GameObject("Item Discovery Preview Light");
            Light keyLight = lightObject.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1f, 0.86f, 0.68f, 1f);
            keyLight.intensity = 1.6f;
            keyLight.cullingMask = 1 << PreviewLayer;
            keyLight.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
            lightObject.transform.SetParent(stage, false);

            // A faint cool fill keeps dark metal readable without washing out the game's palette.
            GameObject fillObject = new GameObject("Item Discovery Preview Fill");
            Light fillLight = fillObject.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.color = new Color(0.58f, 0.72f, 0.82f, 1f);
            fillLight.intensity = 0.65f;
            fillLight.range = 4f;
            fillLight.cullingMask = 1 << PreviewLayer;
            fillObject.transform.position = stage.position + new Vector3(-1f, 1f, -1.3f);
            fillObject.transform.SetParent(stage, true);
        }
    }

    private void ExpandPreviewWindow()
    {
        if (output == null || output.rectTransform.parent is not RectTransform parentRect)
            return;

        RectTransform previewRect = output.rectTransform;
        previewRect.anchorMin = Vector2.zero;
        previewRect.anchorMax = Vector2.one;
        Vector2 expansion = parentRect.rect.size * previewWindowExpansion;
        previewRect.offsetMin = -expansion;
        previewRect.offsetMax = expansion;
    }

    private static void DisableDistanceCulling(GameObject root)
    {
        foreach (LODGroup lodGroup in root.GetComponentsInChildren<LODGroup>(true))
            lodGroup.ForceLOD(0);
    }

    private void CenterAndFitModel()
    {
        if (modelInstance == null) return;
        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        modelInstance.transform.position += stage.position - bounds.center;

        float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        fitScale = maxDimension > 0.0001f ? 1.8f / maxDimension : 1f;
        modelInstance.transform.localScale *= fitScale;
    }

    private void Update()
    {
        if (previewCamera == null || !previewCamera.enabled || modelInstance == null) return;

        if (!ItemDiscoveryScreen.IsShowing)
        {
            previewCamera.enabled = false;
            return;
        }

        float targetYaw = dragging ? yaw : 0f;
        float targetPitch = dragging ? pitch : 0f;
        Quaternion targetRotation = baseRotation * Quaternion.Euler(targetPitch, targetYaw, 0f);
        modelInstance.transform.rotation = Quaternion.Slerp(
            modelInstance.transform.rotation, targetRotation, Time.unscaledDeltaTime * returnSpeed);
        float zoom = dragging ? 1.13f : 1f;
        Vector3 targetScale = Vector3.one * fitScale * zoom;
        modelInstance.transform.localScale = Vector3.Lerp(
            modelInstance.transform.localScale, targetScale, Time.unscaledDeltaTime * returnSpeed);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (modelInstance == null) return;
        dragging = true;
        lastPointer = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || modelInstance == null) return;
        Vector2 delta = eventData.position - lastPointer;
        lastPointer = eventData.position;
        yaw -= delta.x * 0.35f;
        pitch = Mathf.Clamp(pitch + delta.y * 0.25f, -30f, 30f);
    }

    public void OnPointerUp(PointerEventData eventData) => dragging = false;

    private void ClearInstance()
    {
        if (modelInstance == null) return;
        if (Application.isPlaying) Destroy(modelInstance);
        else DestroyImmediate(modelInstance);
        modelInstance = null;
    }

    private static void DisableGameplayComponents(GameObject root)
    {
        foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
            source.enabled = false;
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++) SetLayerRecursively(root.GetChild(i), layer);
    }

    private void OnDestroy()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
