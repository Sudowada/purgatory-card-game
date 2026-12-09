using System.Collections;
using UnityEngine;

/// <summary>
/// Reusable four-digit combination lock for Bram's suitcase. Add this to the suitcase root
/// (which needs a collider), assign the hinged lid and contents root, and set the poster code.
/// </summary>
public sealed class BramSuitcaseLock : WorldInteractable
{
    [Header("Combination")]
    [SerializeField] private string requiredCode = "3218";
    [SerializeField] private bool rememberUnlockBetweenRuns = true;
    [SerializeField] private string persistenceKey = "Purgatory.BramSuitcase.Unlocked";

    [Header("Case parts")]
    [SerializeField] private Transform lid;
    [SerializeField] private Vector3 lidOpenEuler = new Vector3(-105f, 0f, 0f);
    [SerializeField, Min(0.05f)] private float lidOpenDuration = 0.45f;
    [SerializeField] private GameObject rewardContents;

    [Header("Player control")]
    [SerializeField] private FirstPersonController playerController;

    private bool unlocked;
    private bool entryOpen;
    private string typedCode = string.Empty;
    private string statusMessage = string.Empty;
    private Quaternion lidClosedRotation;
    private Coroutine lidRoutine;
    private bool previousControllerEnabled;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    protected override void Awake()
    {
        base.Awake();
        if (lid != null) lidClosedRotation = lid.localRotation;
        if (playerController == null) playerController = FindFirstObjectByType<FirstPersonController>();

        unlocked = rememberUnlockBetweenRuns && PlayerPrefs.GetInt(persistenceKey, 0) == 1;
        if (rewardContents != null) rewardContents.SetActive(unlocked);
        if (unlocked && lid != null) lid.localRotation = Quaternion.Euler(lidOpenEuler);
    }

    protected override void Update()
    {
        if (!entryOpen)
        {
            base.Update();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape)) CloseEntry();
        if (Input.GetKeyDown(KeyCode.Backspace) && typedCode.Length > 0)
            typedCode = typedCode.Substring(0, typedCode.Length - 1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) SubmitCode();

        for (int digit = 0; digit <= 9; digit++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha0 + digit) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0 + digit)))
                AppendDigit(digit);
        }
    }

    protected override void OnInteract()
    {
        if (unlocked) return;

        entryOpen = true;
        typedCode = string.Empty;
        statusMessage = string.Empty;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (playerController != null)
        {
            previousControllerEnabled = playerController.enabled;
            playerController.enabled = false;
        }
    }

    private void OnGUI()
    {
        if (!entryOpen) return;

        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float panelWidth = Mathf.Min(430f, Screen.width * 0.88f);
        float panelHeight = 470f;
        Rect panel = new Rect((Screen.width - panelWidth) * 0.5f, (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
        GUI.Box(panel, GUIContent.none);

        GUIStyle title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 26, fontStyle = FontStyle.Bold };
        GUIStyle label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
        GUIStyle readout = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 34, fontStyle = FontStyle.Bold };
        GUIStyle button = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };

        GUI.Label(new Rect(panel.x + 20f, panel.y + 22f, panel.width - 40f, 42f), "BRAM'S SUITCASE", title);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 66f, panel.width - 40f, 28f), "ENTER THE FOUR-DIGIT COMBINATION", label);
        GUI.Box(new Rect(panel.x + 58f, panel.y + 102f, panel.width - 116f, 58f), DisplayCode(), readout);

        float gap = 8f;
        float keyWidth = (panel.width - 72f - gap * 2f) / 3f;
        float keyHeight = 48f;
        float startX = panel.x + 36f;
        float startY = panel.y + 178f;
        int[] keys = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        for (int i = 0; i < keys.Length; i++)
        {
            int column = i % 3;
            int row = i / 3;
            Rect keyRect = new Rect(startX + column * (keyWidth + gap), startY + row * (keyHeight + gap), keyWidth, keyHeight);
            if (GUI.Button(keyRect, keys[i].ToString(), button)) AppendDigit(keys[i]);
        }

        float bottomY = startY + 3f * (keyHeight + gap);
        if (GUI.Button(new Rect(startX, bottomY, keyWidth, keyHeight), "CLEAR", button)) typedCode = string.Empty;
        if (GUI.Button(new Rect(startX + keyWidth + gap, bottomY, keyWidth, keyHeight), "0", button)) AppendDigit(0);
        if (GUI.Button(new Rect(startX + 2f * (keyWidth + gap), bottomY, keyWidth, keyHeight), "BACKC:\Users\Josh\Purgatory_card_focus\Assets\Balatro-Feel-main (1)\Balatro-Feel-main\Assets\Scripts\RandomEnemyTelegraph.cs
        ", button) && typedCode.Length > 0)
            typedCode = typedCode.Substring(0, typedCode.Length - 1);

        GUI.Label(new Rect(panel.x + 20f, panel.y + 388f, panel.width - 40f, 28f), statusMessage, label);
        if (GUI.Button(new Rect(panel.x + 48f, panel.y + 423f, panel.width - 96f, 38f), "UNLOCK", button)) SubmitCode();
    }

    private string DisplayCode()
    {
        return typedCode.PadRight(4, '•');
    }

    private void AppendDigit(int digit)
    {
        if (typedCode.Length < 4) typedCode += digit.ToString();
    }

    private void SubmitCode()
    {
        if (typedCode.Length != 4)
        {
            statusMessage = "ENTER ALL FOUR DIGITS.";
            return;
        }

        if (typedCode != requiredCode)
        {
            typedCode = string.Empty;
            statusMessage = "THE LOCK DOES NOT TURN.";
            return;
        }

        unlocked = true;
        if (rememberUnlockBetweenRuns)
        {
            PlayerPrefs.SetInt(persistenceKey, 1);
            PlayerPrefs.Save();
        }

        CloseEntry();
        if (rewardContents != null) rewardContents.SetActive(true);
        if (lid != null)
        {
            if (lidRoutine != null) StopCoroutine(lidRoutine);
            lidRoutine = StartCoroutine(OpenLid());
        }
    }

    private IEnumerator OpenLid()
    {
        Quaternion start = lid.localRotation;
        Quaternion end = Quaternion.Euler(lidOpenEuler);
        float elapsed = 0f;
        while (elapsed < lidOpenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / lidOpenDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            lid.localRotation = Quaternion.Slerp(start, end, eased);
            yield return null;
        }

        lid.localRotation = end;
        lidRoutine = null;
    }

    private void CloseEntry()
    {
        entryOpen = false;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (playerController != null) playerController.enabled = previousControllerEnabled;
    }

    [ContextMenu("Reset Suitcase Unlock For Testing")]
    private void ResetUnlockForTesting()
    {
        PlayerPrefs.DeleteKey(persistenceKey);
        unlocked = false;
        if (rewardContents != null) rewardContents.SetActive(false);
        if (lid != null) lid.localRotation = lidClosedRotation;
    }
}
