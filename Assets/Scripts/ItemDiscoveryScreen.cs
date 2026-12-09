using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Reusable item-discovery overlay. Assign a full-screen panel with a dark
/// translucent Image, a CanvasGroup, item name/description, item image, and
/// optional decorative rune Image in the Inspector.
/// </summary>
public enum DiscoveryItemCategory { Collectible, Relic }

public sealed class ItemDiscoveryScreen : MonoBehaviour
{
    public static ItemDiscoveryScreen Instance { get; private set; }
    public static bool IsShowing => Instance != null && Instance.isOpen;

    [Header("Layout")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text descriptionText;
    [Tooltip("TMP label inside the small red category banner.")]
    [SerializeField] private TMP_Text categoryBannerText;
    [Tooltip("Background Image for the small red category banner.")]
    [SerializeField] private Image categoryBannerImage;
    [SerializeField] private Image itemImage;
    [SerializeField] private RectTransform itemVisual;
    [SerializeField] private RectTransform runeGraphic;
    [SerializeField] private GameObject continuePrompt;
        [SerializeField] private GameObject keepsakeAccentLine;
    [SerializeField] private GameObject keepsakeAccentDiamond;
    [SerializeField] private FirstPersonController playerController;

    [Header("Optional background blur")]
    [Tooltip("Assign the room's Volume. The screen temporarily enables Gaussian Depth of Field on its runtime profile.")]
    [SerializeField] private Volume blurVolume;
    [SerializeField, Min(0.05f)] private float gaussianBlurStart = 0.1f;
    [SerializeField, Min(0.1f)] private float gaussianBlurEnd = 4f;

    [Header("Reveal motion")]
    [SerializeField, Min(0.05f)] private float revealDuration = 0.45f;
    [SerializeField, Min(0f)] private float itemBobPixels = 7f;
    [SerializeField, Min(0f)] private float itemSwayDegrees = 2f;
    [SerializeField, Min(0f)] private float runeSpinDegreesPerSecond = 12f;

    private bool isOpen;
    private bool canDismiss;
    private bool controllerWasEnabled;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private Vector3 itemStartScale;
    private Vector3 itemStartPosition;
    private Quaternion itemStartRotation;

    [Header("Item inspection")]
    [SerializeField] private Transform inspectPivot;
    [SerializeField, Min(1f)] private float inspectZoom = 1.12f;
    [SerializeField, Min(0.01f)] private float dragDegreesPerPixel = 0.45f;
    [SerializeField, Range(5f, 45f)] private float maxInspectPitch = 20f;
    [SerializeField, Min(0f)] private float inspectReturnDelay = 0.65f;
    [SerializeField, Min(0.1f)] private float inspectReturnSpeed = 8f;

    private Vector3 inspectStartScale;
    private Quaternion inspectStartRotation;
    private bool pointerInspecting;
    private bool pointerDragged;
    private float inspectUntil;
    private float inspectYaw;
    private float inspectPitch;
    private Vector2 previousPointerPosition;

    private Coroutine revealRoutine;
    private DepthOfField depthOfField;
    private bool depthOfFieldWasActive;
    private DepthOfFieldMode oldMode;
    private float oldGaussianStart;
    private float oldGaussianEnd;
    private float oldGaussianMaxRadius;
    private bool oldModeOverride;
    private bool oldStartOverride;
    private bool oldEndOverride;
    private bool oldRadiusOverride;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        if (panelRoot == gameObject)
        {
            Debug.LogError("[ItemDiscoveryScreen] Panel Root must be a child, not the object holding this component.", this);
            panelRoot = null;
        }
        if (panelRoot != null) panelRoot.SetActive(false);
                if (keepsakeAccentLine != null) keepsakeAccentLine.SetActive(false);
        if (keepsakeAccentDiamond != null) keepsakeAccentDiamond.SetActive(false);
        if (continuePrompt != null) continuePrompt.SetActive(false);
        if (itemVisual != null)
        {
            itemStartScale = itemVisual.localScale;
            itemStartPosition = itemVisual.localPosition;
            itemStartRotation = itemVisual.localRotation;
        }
    }

        private void Update()
    {
        if (!isOpen) return;

        if (itemVisual != null)
        {
            float t = Time.unscaledTime;
            itemVisual.localPosition = itemStartPosition +
                Vector3.up * (Mathf.Sin(t * 2.1f) * itemBobPixels);
            itemVisual.localRotation = itemStartRotation *
                Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.5f) * itemSwayDegrees);
        }

        if (runeGraphic != null)
            runeGraphic.Rotate(0f, 0f, runeSpinDegreesPerSecond * Time.unscaledDeltaTime);

        if (!canDismiss) return;

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool spacePressed = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        if (spacePressed)
        {
            Close();
            return;
        }

        if (mouse == null)
        {
            UpdateInspectionPose();
            return;
        }

        Vector2 pointerPosition = mouse.position.ReadValue();
        bool overItem = itemVisual != null &&
            RectTransformUtility.RectangleContainsScreenPoint(itemVisual, pointerPosition, null);

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (!overItem)
            {
                Close();
                return;
            }

            pointerInspecting = true;
            pointerDragged = false;
            previousPointerPosition = pointerPosition;
            inspectUntil = Time.unscaledTime + inspectReturnDelay;
        }

        if (pointerInspecting && mouse.leftButton.isPressed)
        {
            Vector2 pointerDelta = pointerPosition - previousPointerPosition;
            if (pointerDelta.sqrMagnitude >= 4f) pointerDragged = true;

            if (pointerDragged)
            {
                inspectYaw += pointerDelta.x * dragDegreesPerPixel;
                inspectPitch = Mathf.Clamp(
                    inspectPitch - pointerDelta.y * dragDegreesPerPixel,
                    -maxInspectPitch, maxInspectPitch);
            }

            previousPointerPosition = pointerPosition;
            inspectUntil = Time.unscaledTime + inspectReturnDelay;
        }

        if (pointerInspecting && mouse.leftButton.wasReleasedThisFrame)
        {
            pointerInspecting = false;
            inspectUntil = Time.unscaledTime + inspectReturnDelay;
        }

        UpdateInspectionPose();
    }

    private void UpdateInspectionPose()
    {
        if (inspectPivot == null) return;

        bool remainZoomed = pointerInspecting || Time.unscaledTime < inspectUntil;
        float blend = 1f - Mathf.Exp(-inspectReturnSpeed * Time.unscaledDeltaTime);
        Vector3 targetScale = inspectStartScale * (remainZoomed ? inspectZoom : 1f);
        Quaternion targetRotation = pointerInspecting
            ? inspectStartRotation * Quaternion.Euler(inspectPitch, inspectYaw, 0f)
            : inspectStartRotation;

        inspectPivot.localScale = Vector3.Lerp(inspectPivot.localScale, targetScale, blend);
        inspectPivot.localRotation = Quaternion.Slerp(inspectPivot.localRotation, targetRotation, blend);
    }

    /// <summary>Opens the reusable discovery screen. Returns false if not configured or already open.</summary>
    public bool Show(Sprite sprite, string displayName, string description, DiscoveryItemCategory category, GameObject previewModel = null, Vector3 previewRotation = default)
    {
        if (isOpen) return false;
        if (panelRoot == null || panelGroup == null)
        {
            Debug.LogWarning("[ItemDiscoveryScreen] Assign Panel Root and CanvasGroup before showing a discovery.", this);
            return false;
        }

        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();

        previousCursorVisible = Cursor.visible;
        previousCursorLock = Cursor.lockState;
        controllerWasEnabled = playerController != null && playerController.enabled;
        if (playerController != null) playerController.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (itemNameText != null) itemNameText.text = displayName ?? string.Empty;
        if (descriptionText != null) descriptionText.text = description ?? string.Empty;
        if (categoryBannerText != null)
            categoryBannerText.text = category == DiscoveryItemCategory.Relic ? "RELIC" : "COLLECTIBLE";
        if (categoryBannerImage != null)
            categoryBannerImage.color = new Color32(143, 58, 50, 255);
        if (itemImage != null)
        {
            itemImage.sprite = sprite;
            itemImage.enabled = sprite != null;
        }

                ItemDiscoveryModelViewer modelViewer = GetComponent<ItemDiscoveryModelViewer>();
        if (previewModel != null)
        {
            if (modelViewer == null) modelViewer = gameObject.AddComponent<ItemDiscoveryModelViewer>();
            modelViewer.Show(previewModel, previewRotation, itemImage);
        }
        else if (modelViewer != null)
        {
            modelViewer.Hide();
        }

if (itemVisual != null)
        {
            itemStartScale = itemVisual.localScale;
            itemStartPosition = itemVisual.localPosition;
            itemStartRotation = itemVisual.localRotation;
            itemVisual.localScale = itemStartScale * 0.78f;
        }
        if (inspectPivot != null)
        {
            inspectStartScale = inspectPivot.localScale;
            inspectStartRotation = inspectPivot.localRotation;
        }
        pointerInspecting = false;
        pointerDragged = false;
        inspectYaw = 0f;
        inspectPitch = 0f;
        inspectUntil = 0f;


        panelRoot.SetActive(true);
                if (keepsakeAccentLine != null) keepsakeAccentLine.SetActive(true);
        if (keepsakeAccentDiamond != null) keepsakeAccentDiamond.SetActive(true);
        if (continuePrompt != null) continuePrompt.SetActive(false);
        panelGroup.alpha = 0f;
        panelGroup.interactable = true;
        panelGroup.blocksRaycasts = true;
        isOpen = true;
        canDismiss = false;
        EnableBlur();

        if (revealRoutine != null) StopCoroutine(revealRoutine);
        revealRoutine = StartCoroutine(Reveal());
        return true;
    }

    private IEnumerator Reveal()
    {
        float elapsed = 0f;
        while (elapsed < revealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / revealDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            panelGroup.alpha = eased;
            if (itemVisual != null)
                itemVisual.localScale = Vector3.Lerp(itemStartScale * 0.78f, itemStartScale, eased);
            yield return null;
        }

        panelGroup.alpha = 1f;
        if (itemVisual != null) itemVisual.localScale = itemStartScale;
        canDismiss = true;
        if (continuePrompt != null) continuePrompt.SetActive(true);
        revealRoutine = null;
    }

    private void Close()
    {
        if (!isOpen || !canDismiss) return;
        isOpen = false;
        canDismiss = false;
        pointerInspecting = false;
        pointerDragged = false;
        inspectUntil = 0f;
        if (inspectPivot != null)
        {
            inspectPivot.localScale = inspectStartScale;
            inspectPivot.localRotation = inspectStartRotation;
        }


        if (itemVisual != null)
        {
            itemVisual.localPosition = itemStartPosition;
            itemVisual.localRotation = itemStartRotation;
            itemVisual.localScale = itemStartScale;
        }

        RestoreBlur();
        panelGroup.interactable = false;
        panelGroup.blocksRaycasts = false;
        panelRoot.SetActive(false);
                if (keepsakeAccentLine != null) keepsakeAccentLine.SetActive(false);
        if (keepsakeAccentDiamond != null) keepsakeAccentDiamond.SetActive(false);

        if (playerController != null) playerController.enabled = controllerWasEnabled;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void EnableBlur()
    {
        depthOfField = null;
        if (blurVolume == null || blurVolume.profile == null) return;

        var profile = blurVolume.profile;
        if (!profile.TryGet(out depthOfField))
            depthOfField = profile.Add<DepthOfField>(true);

        depthOfFieldWasActive = depthOfField.active;
        oldMode = depthOfField.mode.value;
        oldGaussianStart = depthOfField.gaussianStart.value;
        oldGaussianEnd = depthOfField.gaussianEnd.value;
        oldGaussianMaxRadius = depthOfField.gaussianMaxRadius.value;
        oldModeOverride = depthOfField.mode.overrideState;
        oldStartOverride = depthOfField.gaussianStart.overrideState;
        oldEndOverride = depthOfField.gaussianEnd.overrideState;
        oldRadiusOverride = depthOfField.gaussianMaxRadius.overrideState;

        depthOfField.active = true;
        depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
        depthOfField.gaussianStart.Override(gaussianBlurStart);
        depthOfField.gaussianEnd.Override(gaussianBlurEnd);
        depthOfField.gaussianMaxRadius.Override(1f);
    }

    private void RestoreBlur()
    {
        if (depthOfField == null) return;
        depthOfField.active = depthOfFieldWasActive;
        depthOfField.mode.value = oldMode;
        depthOfField.gaussianStart.value = oldGaussianStart;
        depthOfField.gaussianEnd.value = oldGaussianEnd;
        depthOfField.gaussianMaxRadius.value = oldGaussianMaxRadius;
        depthOfField.mode.overrideState = oldModeOverride;
        depthOfField.gaussianStart.overrideState = oldStartOverride;
        depthOfField.gaussianEnd.overrideState = oldEndOverride;
        depthOfField.gaussianMaxRadius.overrideState = oldRadiusOverride;
        depthOfField = null;
    }

    private void OnDestroy()
    {
        RestoreBlur();
        if (Instance == this) Instance = null;
    }
}
