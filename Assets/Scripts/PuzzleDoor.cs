using UnityEngine;
using System.Collections;

/// <summary>
/// Attach to the door or compartment that unlocks when the switch puzzle is solved.
/// Hook OnPuzzleSolved() into SwitchSequencePuzzle's onPuzzleSolved UnityEvent.
/// </summary>
public class PuzzleDoor : MonoBehaviour
{
    [Header("Open Animation")]
    public Transform doorTransform;
    public Vector3 closedPosition;
    public Vector3 openPosition;
    public Vector3 closedRotation;
    public Vector3 openRotation;

    [Tooltip("Total time for the quick drop, impact bounce, and settle.")]
    public float motionDuration = 0.65f;

    [Tooltip("Brief pause after the unlock sound, before the panel starts moving.")]
    public float preOpenDelay = 0.15f;

    [Tooltip("How far the panel swings past its open angle when it hits.")]
    public float impactOvershootDegrees = 4f;

    [Tooltip("Small rebound toward closed before the panel settles open.")]
    public float reboundDegrees = 1.5f;

    [Tooltip("Fraction of the drop spent reaching the impact pose.")]
    [Range(0.5f, 0.9f)]
    public float dropFraction = 0.78f;

    [Tooltip("Ease-in curve makes the panel begin gently and accelerate into the drop.")]
    public AnimationCurve openingEase = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 2.2f, 2.2f));

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip openClip;
    public AudioClip unlockClip;

    [Header("Reward")]
    [Tooltip("Object to reveal/enable when door opens (relic, item, etc.)")]
    public GameObject hiddenReward;

    private bool _isOpen = false;

    void Start()
    {
        if (doorTransform != null)
        {
            doorTransform.localPosition = closedPosition;
            doorTransform.localEulerAngles = closedRotation;
        }

        if (hiddenReward != null)
            hiddenReward.SetActive(false);
    }

    /// <summary>
    /// Called by SwitchSequencePuzzle's onPuzzleSolved UnityEvent.
    /// Also called on Start if puzzle was already solved in a previous run.
    /// </summary>
    public void OnPuzzleSolved()
    {
        if (_isOpen) return;
        StartCoroutine(OpenDoor());
    }

    IEnumerator OpenDoor()
    {
        _isOpen = true;

        if (audioSource != null && unlockClip != null)
            audioSource.PlayOneShot(unlockClip);

        yield return new WaitForSeconds(preOpenDelay);

        if (audioSource != null && openClip != null)
            audioSource.PlayOneShot(openClip);

        if (doorTransform != null)
        {
            Vector3 startPosition = doorTransform.localPosition;
            Quaternion startRotation = doorTransform.localRotation;
            Quaternion openTargetRotation = Quaternion.Euler(openRotation);

            GetHingeAxis(out int hingeAxis, out float openDirection);
            Vector3 impactEuler = openRotation;
            Vector3 reboundEuler = openRotation;

            if (hingeAxis >= 0)
            {
                impactEuler[hingeAxis] += openDirection * impactOvershootDegrees;
                reboundEuler[hingeAxis] -= openDirection * reboundDegrees;
            }

            Quaternion impactRotation = Quaternion.Euler(impactEuler);
            Quaternion reboundRotation = Quaternion.Euler(reboundEuler);

            float totalDuration = Mathf.Max(0.1f, motionDuration);
            float dropDuration = totalDuration * Mathf.Clamp(dropFraction, 0.5f, 0.9f);
            float bounceDuration = totalDuration * 0.12f;
            float settleDuration = Mathf.Max(0.05f, totalDuration - dropDuration - bounceDuration);

            yield return AnimatePose(
                startPosition,
                startRotation,
                openPosition,
                impactRotation,
                dropDuration,
                openingEase);

            Vector3 reboundPosition = Vector3.Lerp(openPosition, startPosition, 0.015f);
            yield return AnimatePose(
                openPosition,
                impactRotation,
                reboundPosition,
                reboundRotation,
                bounceDuration,
                EaseOutCurve());

            yield return AnimatePose(
                reboundPosition,
                reboundRotation,
                openPosition,
                openTargetRotation,
                settleDuration,
                EaseOutCurve());

            doorTransform.localPosition = openPosition;
            doorTransform.localRotation = openTargetRotation;
        }

        if (hiddenReward != null)
        {
            yield return new WaitForSeconds(0.3f);
            hiddenReward.SetActive(true);
        }

        Debug.Log("[PuzzleDoor] Door opened and reward revealed.");
    }

    IEnumerator AnimatePose(
        Vector3 startPosition,
        Quaternion startRotation,
        Vector3 targetPosition,
        Quaternion targetRotation,
        float duration,
        AnimationCurve curve)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = curve != null ? curve.Evaluate(t) : t;

            doorTransform.localPosition = Vector3.LerpUnclamped(startPosition, targetPosition, easedT);
            doorTransform.localRotation = Quaternion.SlerpUnclamped(startRotation, targetRotation, easedT);
            yield return null;
        }

        doorTransform.localPosition = targetPosition;
        doorTransform.localRotation = targetRotation;
    }

    void GetHingeAxis(out int axis, out float direction)
    {
        Vector3 rotationDelta = new Vector3(
            Mathf.DeltaAngle(closedRotation.x, openRotation.x),
            Mathf.DeltaAngle(closedRotation.y, openRotation.y),
            Mathf.DeltaAngle(closedRotation.z, openRotation.z));

        axis = 0;
        float largestDelta = Mathf.Abs(rotationDelta.x);

        if (Mathf.Abs(rotationDelta.y) > largestDelta)
        {
            axis = 1;
            largestDelta = Mathf.Abs(rotationDelta.y);
        }

        if (Mathf.Abs(rotationDelta.z) > largestDelta)
        {
            axis = 2;
            largestDelta = Mathf.Abs(rotationDelta.z);
        }

        if (largestDelta < 0.01f)
        {
            axis = -1;
            direction = 0f;
            return;
        }

        direction = Mathf.Sign(rotationDelta[axis]);
    }

    AnimationCurve EaseOutCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 3f, 3f),
            new Keyframe(1f, 1f, 0f, 0f));
    }
}
