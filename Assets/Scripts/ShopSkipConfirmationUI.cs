using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ShopSkipConfirmationUI : MonoBehaviour
{
    private static readonly Color BackdropColor = new Color(0.01f, 0.008f, 0.006f, 0.76f);
    private static readonly Color PanelColor = new Color(0.055f, 0.043f, 0.032f, 0.98f);
    private static readonly Color BrassColor = new Color(0.62f, 0.46f, 0.21f, 1f);
    private static readonly Color InnerBrassColor = new Color(0.25f, 0.19f, 0.10f, 1f);
    private static readonly Color TextColor = new Color(0.91f, 0.83f, 0.67f, 1f);
    private static readonly Color GreenColor = new Color(0.16f, 0.29f, 0.19f, 1f);
    private static readonly Color BurgundyColor = new Color(0.34f, 0.13f, 0.16f, 1f);

    private GameObject canvasRoot;
    private GameObject checkMark;
    private bool doNotShowAgain;
    private bool isOpen;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private Action<bool, bool> onResult;

    public bool IsOpen => isOpen;

    public void Show(Action<bool, bool> result)
    {
        BuildIfNeeded();
        if (isOpen) return;

        onResult = result;
        doNotShowAgain = false;
        if (checkMark != null) checkMark.SetActive(false);

        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        isOpen = true;
        canvasRoot.SetActive(true);
    }

    private void BuildIfNeeded()
    {
        if (canvasRoot != null) return;

        canvasRoot = new GameObject(
            "ShopSkipConfirmationCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);

        Canvas canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 220;

        CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform backdrop = CreateRect("Dim", canvasRoot.transform, Vector2.zero, Vector2.one);
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        backdrop.gameObject.AddComponent<Image>().color = BackdropColor;
        backdrop.GetComponent<Image>().raycastTarget = true;

        RectTransform panel = CreateRect("Modal", canvasRoot.transform, Vector2.one * 0.5f, Vector2.one * 0.5f);
        panel.sizeDelta = new Vector2(960f, 440f);
        Image panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = PanelColor;
        panelImage.raycastTarget = true;

        Outline outerBorder = panel.gameObject.AddComponent<Outline>();
        outerBorder.effectColor = BrassColor;
        outerBorder.effectDistance = new Vector2(3f, -3f);

        Outline innerBorder = panel.gameObject.AddComponent<Outline>();
        innerBorder.effectColor = InnerBrassColor;
        innerBorder.effectDistance = new Vector2(-3f, 3f);

        TMP_FontAsset pixelFont = Resources.Load<TMP_FontAsset>("Fonts/PixelOperator SDF");

        CreateText("RuleLeft", panel, pixelFont, "—", 25f, TextColor,
            new Vector2(-300f, 150f), new Vector2(160f, 46f), TextAlignmentOptions.Center);
        CreateText("RuleRight", panel, pixelFont, "—", 25f, TextColor,
            new Vector2(300f, 150f), new Vector2(160f, 46f), TextAlignmentOptions.Center);
        CreateText("Heading", panel, pixelFont, "SKIP THE SHOP?", 32f, TextColor,
            new Vector2(0f, 150f), new Vector2(440f, 54f), TextAlignmentOptions.Center);

        CreateText("Question", panel, pixelFont,
            "You haven't visited the shop this round.\nStart the next round anyway?",
            24f, TextColor, new Vector2(0f, 55f), new Vector2(840f, 100f),
            TextAlignmentOptions.Center);

        RectTransform toggleRect = CreateRect("RememberChoice", panel,
            Vector2.one * 0.5f, Vector2.one * 0.5f);
        toggleRect.anchoredPosition = new Vector2(0f, -43f);
        toggleRect.sizeDelta = new Vector2(570f, 48f);
        Image toggleHitArea = toggleRect.gameObject.AddComponent<Image>();
        toggleHitArea.color = Color.clear;
        toggleHitArea.raycastTarget = true;
        Button toggleButton = toggleRect.gameObject.AddComponent<Button>();
        toggleButton.targetGraphic = toggleHitArea;
        toggleButton.onClick.AddListener(ToggleRememberChoice);

        RectTransform boxRect = CreateRect("Checkbox", toggleRect,
            Vector2.one * 0.5f, Vector2.one * 0.5f);
        boxRect.anchoredPosition = new Vector2(-245f, 0f);
        boxRect.sizeDelta = new Vector2(32f, 32f);
        Image boxImage = boxRect.gameObject.AddComponent<Image>();
        boxImage.color = new Color(0.10f, 0.075f, 0.05f, 1f);
        Outline boxOutline = boxRect.gameObject.AddComponent<Outline>();
        boxOutline.effectColor = BrassColor;
        boxOutline.effectDistance = new Vector2(2f, -2f);

        RectTransform checkRect = CreateRect("CheckMark", boxRect,
            Vector2.zero, Vector2.one);
        checkRect.offsetMin = Vector2.zero;
        checkRect.offsetMax = Vector2.zero;
        TMP_Text checkText = checkRect.gameObject.AddComponent<TextMeshProUGUI>();
        checkText.text = "✓";
        checkText.font = pixelFont;
        checkText.fontSize = 25f;
        checkText.color = TextColor;
        checkText.alignment = TextAlignmentOptions.Center;
        checkMark = checkRect.gameObject;
        checkMark.SetActive(false);

        CreateText("RememberLabel", toggleRect, pixelFont, "Do not show again this run",
            20f, TextColor, new Vector2(28f, 0f), new Vector2(450f, 42f),
            TextAlignmentOptions.Left);

        CreateButton(panel, "Confirm", "Yes, start round", GreenColor,
            new Vector2(-230f, -145f), () => Finish(true), pixelFont);
        CreateButton(panel, "Return", "No, take me back", BurgundyColor,
            new Vector2(230f, -145f), () => Finish(false), pixelFont);

        canvasRoot.SetActive(false);
    }

    private static RectTransform CreateRect(
        string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        TMP_FontAsset font,
        string value,
        float size,
        Color color,
        Vector2 position,
        Vector2 dimensions,
        TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(objectName, parent, Vector2.one * 0.5f, Vector2.one * 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;

        TMP_Text text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = true;
        text.raycastTarget = false;
        return text;
    }

    private static void CreateButton(
        Transform parent,
        string objectName,
        string label,
        Color fill,
        Vector2 position,
        UnityEngine.Events.UnityAction onClick,
        TMP_FontAsset font)
    {
        RectTransform rect = CreateRect(objectName, parent, Vector2.one * 0.5f, Vector2.one * 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(410f, 72f);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = fill;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = BrassColor;
        outline.effectDistance = new Vector2(3f, -3f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = fill;
        colors.highlightedColor = Color.Lerp(fill, BrassColor, 0.22f);
        colors.pressedColor = Color.Lerp(fill, Color.black, 0.18f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        TMP_Text text = CreateText("Label", rect, font, label, 23f, TextColor,
            Vector2.zero, new Vector2(390f, 62f), TextAlignmentOptions.Center);
    }

    private void ToggleRememberChoice()
    {
        doNotShowAgain = !doNotShowAgain;
        if (checkMark != null) checkMark.SetActive(doNotShowAgain);
    }

    private void Finish(bool confirmed)
    {
        if (!isOpen) return;

        isOpen = false;
        canvasRoot.SetActive(false);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        Action<bool, bool> callback = onResult;
        onResult = null;
        callback?.Invoke(confirmed, doNotShowAgain);
    }
}
