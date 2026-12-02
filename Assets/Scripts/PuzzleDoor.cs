using UnityEngine;
using System.Collections;

/// <summary>
/// Attach to the door or compartment that unlocks when the switch puzzle is solved.
/// Hook OnPuzzleSolved() into the puzzle's solved UnityEvent.
/// </summary>
public class PuzzleDoor : MonoBehaviour
{
    [Header("Open Animation")]
    public Transform doorTransform;
    public Vector3 closedPosition;
    public Vector3 openPosition;
    public Vector3 closedRotation;
    public Vector3 openRotation;
    [Tooltip("Shorter times make the hatch pop open more sharply.")]
    public float openDuration = 0.75f;
    [Tooltip("Use a fast initial push that eases into the open stop.")]
    public bool usePopEase = true;
    [Range(1f, 6f)] public float popEasePower = 3.5f;
    [Tooltip("Optional custom curve when Use Pop Ease is disabled.")]
    public AnimationCurve openCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Impact Bounce")]
    [Tooltip("After reaching its open pose, the door rebounds slightly and settles back into that pose.")]
    public bool bounceAfterImpact = true;
    [Tooltip("Fraction of the opening movement used for the rebound. Small values feel like a metal hatch hitting a stop.")]
    [Range(0f, 0.25f)] public float reboundFraction = 0.07f;
    [Tooltip("Brief pause at the open pose before the rebound.")]
    public float impactPause = 0.025f;
    [Tooltip("Total time for the rebound and settle motion.")]
    public float reboundDuration = 0.24f;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip   openClip;
    public AudioClip   unlockClip;

    [Header("Reward")]
    [Tooltip("Object to reveal/enable when door opens (relic, item, etc.)")]
    public GameObject hiddenReward;

    private bool _isOpen = false;

    void Start()
    {
        // Set initial closed state
        if (doorTransform != null)
        {
            doorTransform.localPosition = closedPosition;
            doorTransform.localEulerAngles = closedRotation;
        }

        // Hide reward until solved
        if (hiddenReward != null)
            hiddenReward.SetActive(false);
    }

    /// <summary>
    /// Called by the puzzle's solved UnityEvent.
    /// Also called on Start if the puzzle was already solved in a previous run.
    /// </summary>
    public void OnPuzzleSolved()
    {
        if (_isOpen) return;
        StartCoroutine(OpenDoor());
    }

    IEnumerator OpenDoor()
    {
        _isOpen = true;

        // Play unlock sound first
        if (audioSource != null && unlockClip != null)
            audioSource.PlayOneShot(unlockClip);

        yield return new WaitForSeconds(0.4f);

        // Animate the door to its open pose with a quick pop, unless a custom curve is preferred.
        if (doorTransform != null)
        {
            float elapsed = 0f;
            Vector3 startPos = doorTransform.localPosition;
            Quaternion startRot = doorTransform.localRotation;
            Quaternion targetRot = Quaternion.Euler(openRotation);

            while (elapsed < openDuration)
            {
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / openDuration);
                float t = usePopEase
                    ? 1f - Mathf.Pow(1f - normalizedTime, popEasePower)
                    : openCurve.Evaluate(normalizedTime);

                doorTransform.localPosition = Vector3.Lerp(startPos, openPosition, t);
                doorTransform.localRotation = Quaternion.Slerp(startRot, targetRot, t);
                yield return null;
            }

            doorTransform.localPosition = openPosition;
            doorTransform.localRotation = targetRot;

            // The clank lands as the hatch hits its open stop.
            if (audioSource != null && openClip != null)
                audioSource.PlayOneShot(openClip);

            if (bounceAfterImpact && reboundFraction > 0f && reboundDuration > 0f)
            {
                if (impactPause > 0f)
                    yield return new WaitForSeconds(impactPause);

                Vector3 impactPosition = openPosition;
                Quaternion impactRotation = targetRot;
                Quaternion closedRot = Quaternion.Euler(closedRotation);

                Vector3 reboundPosition = Vector3.Lerp(
                    impactPosition, closedPosition, reboundFraction);
                Quaternion reboundRotation = Quaternion.Slerp(
                    impactRotation, closedRot, reboundFraction);

                float reboundTime = reboundDuration * 0.42f;
                yield return AnimateLocalPose(
                    impactPosition, reboundPosition,
                    impactRotation, reboundRotation,
                    reboundTime);

                yield return AnimateLocalPose(
                    reboundPosition, impactPosition,
                    reboundRotation, impactRotation,
                    reboundDuration - reboundTime);

                // Avoid accumulating interpolation error; leave it exactly at the authored open pose.
                doorTransform.localPosition = openPosition;
                doorTransform.localRotation = targetRot;
            }
        }
        else if (audioSource != null && openClip != null)
        {
            audioSource.PlayOneShot(openClip);
        }

        // Reveal the reward
        if (hiddenReward != null)
        {
            yield return new WaitForSeconds(0.3f);
            hiddenReward.SetActive(true);
        }

        Debug.Log("[PuzzleDoor] Door opened and reward revealed.");
    }

    IEnumerator AnimateLocalPose(
        Vector3 fromPosition,
        Vector3 toPosition,
        Quaternion fromRotation,
        Quaternion toRotation,
        float duration)
    {
        if (duration <= 0f)
        {
            doorTransform.localPosition = toPosition;
            doorTransform.localRotation = toRotation;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            doorTransform.localPosition = Vector3.Lerp(fromPosition, toPosition, t);
            doorTransform.localRotation = Quaternion.Slerp(fromRotation, toRotation, t);
            yield return null;
        }

        doorTransform.localPosition = toPosition;
        doorTransform.localRotation = toRotation;
    }
}
