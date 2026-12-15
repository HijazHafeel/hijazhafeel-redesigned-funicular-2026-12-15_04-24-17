using Unity.Scripting.LifecycleManagement;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[AutoStaticsCleanup]
public sealed partial class BowlingAudioManager : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float masterVolume = 0.55f;
    [SerializeField] AudioClip ambientClip;
    [SerializeField] AudioClip rollingClip;

    AudioSource effectsSource;
    AudioSource ambientSource;
    AudioSource rollingSource;
    AudioClip pickupClip;
    AudioClip releaseClip;
    AudioClip impactClip;
    AudioClip strikeClip;
    AudioClip spareClip;

    public static BowlingAudioManager Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        AudioSource[] sources = GetComponents<AudioSource>();
        effectsSource = sources[0];
        effectsSource.playOnAwake = false;
        effectsSource.volume = masterVolume;
        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.loop = true;
        ambientSource.playOnAwake = false;
        ambientSource.volume = masterVolume * 0.12f;
        rollingSource = gameObject.AddComponent<AudioSource>();
        rollingSource.loop = true;
        rollingSource.playOnAwake = false;
        rollingSource.volume = masterVolume * 0.18f;

        pickupClip = CreateTone("Bowling_Pickup", 520f, 0.1f, 0.16f);
        releaseClip = CreateTone("Bowling_Release", 185f, 0.2f, 0.2f);
        impactClip = CreateTone("Bowling_Pin_Impact", 115f, 0.24f, 0.28f);
        strikeClip = CreateTone("Bowling_Strike", 680f, 0.45f, 0.24f);
        spareClip = CreateTone("Bowling_Spare", 440f, 0.32f, 0.2f);

        ambientSource.clip = ambientClip != null ? ambientClip : CreateAmbient();
        rollingSource.clip = rollingClip != null ? rollingClip : CreateTone("Bowling_Roll", 73f, 1.2f, 0.025f);
        ambientSource.Play();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void PlayPickup()
    {
        effectsSource.PlayOneShot(pickupClip, masterVolume * 0.38f);
    }

    public void PlayRelease()
    {
        effectsSource.PlayOneShot(releaseClip, masterVolume * 0.48f);
    }

    public void PlayPinImpact(float intensity)
    {
        effectsSource.PlayOneShot(impactClip, masterVolume * Mathf.Clamp(intensity / 9f, 0.22f, 0.8f));
    }

    public void PlayFrameResult(bool strike)
    {
        effectsSource.PlayOneShot(strike ? strikeClip : spareClip, masterVolume * 0.6f);
    }

    public void SetRolling(bool rolling)
    {
        if (rolling && !rollingSource.isPlaying)
            rollingSource.Play();
        else if (!rolling && rollingSource.isPlaying)
            rollingSource.Stop();
    }

    static AudioClip CreateTone(string name, float frequency, float duration, float amplitude)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = (float)i / sampleRate;
            float envelope = Mathf.Min(1f, i / (sampleRate * 0.025f)) *
                             Mathf.Clamp01((samples.Length - i) / (sampleRate * 0.06f));
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) * amplitude * envelope;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static AudioClip CreateAmbient()
    {
        const int sampleRate = 22050;
        const int seconds = 5;
        int sampleCount = sampleRate * seconds;
        float[] samples = new float[sampleCount];
        uint random = 0x9E3779B9;
        for (int i = 0; i < samples.Length; i++)
        {
            random = 1664525u * random + 1013904223u;
            float noise = ((random >> 8) / 16777216f - 0.5f) * 0.008f;
            float time = (float)i / sampleRate;
            samples[i] = Mathf.Sin(2f * Mathf.PI * 86f * time) * 0.012f +
                         Mathf.Sin(2f * Mathf.PI * 109f * time) * 0.008f + noise;
        }

        AudioClip clip = AudioClip.Create("Bowling_Ambient", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
