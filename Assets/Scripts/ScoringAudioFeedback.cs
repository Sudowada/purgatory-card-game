using UnityEngine;

public sealed class ScoringAudioFeedback : MonoBehaviour
{
    [Header("Audio Sources")]
    [SerializeField] private AudioSource cueSource;
    [SerializeField] private AudioSource scoreTickSource;

    [Header("Audio Clips")]
    [SerializeField] private AudioClip cardCommitClip;
    [SerializeField] private AudioClip comboRevealClip;
    [SerializeField] private AudioClip scoreTickClip;
    [SerializeField] private AudioClip multiplierClip;
    [SerializeField] private AudioClip scoreResolveClip;
    [SerializeField] private AudioClip targetClearClip;

    [Header("Pitch")]
    [SerializeField, Min(0.1f)] private float comboLowPitch = 0.9f;
    [SerializeField, Min(0.1f)] private float comboHighPitch = 1.3f;
    [SerializeField, Min(0.1f)] private float tickLowPitch = 0.9f;
    [SerializeField, Min(0.1f)] private float tickHighPitch = 1.4f;
    [SerializeField, Range(0f, 0.1f)] private float pitchVariation = 0.02f;

    private void Awake()
    {
        if (cueSource == null)
            cueSource = gameObject.AddComponent<AudioSource>();
        if (scoreTickSource == null)
            scoreTickSource = gameObject.AddComponent<AudioSource>();

        cueSource.playOnAwake = false;
        scoreTickSource.playOnAwake = false;
    }

    public void PlayCardCommit()
    {
        PlayCue(cardCommitClip, 1f);
    }

    public void PlayComboReveal(string comboName)
    {
        float rank = Mathf.Clamp01(ComboRank(comboName) / 8f);
        PlayCue(comboRevealClip, Mathf.Lerp(comboLowPitch, comboHighPitch, rank));
    }

    public void PlayScoreTick(float progress)
    {
        if (scoreTickClip == null || scoreTickSource == null)
            return;

        float pitch = Mathf.Lerp(tickLowPitch, tickHighPitch, Mathf.Clamp01(progress));
        scoreTickSource.pitch = AddVariation(pitch);
        scoreTickSource.PlayOneShot(scoreTickClip);
    }

    public void PlayMultiplierReveal(float additiveMult, float multiplicativeMult)
    {
        float strength = Mathf.Clamp01((Mathf.Max(0f, additiveMult - 1f) +
                                        Mathf.Max(0f, multiplicativeMult - 1f) * 4f) / 12f);
        PlayCue(multiplierClip, Mathf.Lerp(0.95f, 1.25f, strength));
    }

    public void PlayScoreResolve(bool targetCleared)
    {
        PlayCue(targetCleared && targetClearClip != null ? targetClearClip : scoreResolveClip, 1f);
    }

    private void PlayCue(AudioClip clip, float pitch)
    {
        if (clip == null || cueSource == null)
            return;

        cueSource.pitch = AddVariation(pitch);
        cueSource.PlayOneShot(clip);
    }

    private float AddVariation(float pitch)
    {
        return pitch + Random.Range(-pitchVariation, pitchVariation);
    }

    private static int ComboRank(string comboName)
    {
        if (string.IsNullOrEmpty(comboName))
            return 0;

        string name = comboName.ToLowerInvariant()
            .Replace(" ", "")
            .Replace("_", "")
            .Replace("-", "");
        if (name.Contains("five")) return 8;
        if (name.Contains("four")) return 7;
        if (name.Contains("full")) return 6;
        if (name.Contains("royal")) return 5;
        if (name.Contains("straight") || name.Contains("run")) return 4;
        if (name.Contains("three") || name.Contains("trips")) return 3;
        if (name.Contains("twopair")) return 2;
        if (name.Contains("pair")) return 1;
        return 0;
    }
}
