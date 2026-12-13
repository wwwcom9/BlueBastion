using UnityEngine;

/// <summary>
/// 音效总控：所有音效和 BGM 都由代码实时合成，不需要导入任何音频素材。
/// 提供静态方法给其他脚本调用，例如 AudioManager.PlayBuild()。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("音效开关")]
    public bool sfxOn = true;

    [Header("BGM 开关")]
    public bool bgmOn = true;

    private AudioSource sfxSource;
    private AudioSource bgmSource;

    private AudioClip sfxBuild;
    private AudioClip sfxUpgrade;
    private AudioClip sfxAttack;
    private AudioClip sfxDeath;
    private AudioClip sfxClick;
    private AudioClip sfxWin;
    private AudioClip sfxLose;
    private AudioClip bgmClip;

    // 攻速高的塔会疯狂触发攻击音，做个限流
    private float lastAttackTime;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.volume = 0.55f;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.volume = 0.18f;

        sfxClick = MakeTone("click", 0.07f, 1200f, 900f, 0.35f);
        sfxBuild = MakeTone("build", 0.22f, 520f, 1040f, 0.55f);
        sfxUpgrade = MakeTone("upgrade", 0.28f, 700f, 1400f, 0.55f);
        sfxAttack = MakeNoise("attack", 0.06f, 0.5f, 1800f);
        sfxDeath = MakeTone("death", 0.30f, 420f, 110f, 0.5f);
        sfxWin = MakeArpeggio("win", new float[] { 523f, 659f, 784f, 1047f }, 0.12f);
        sfxLose = MakeArpeggio("lose", new float[] { 392f, 330f, 262f, 196f }, 0.18f);
        bgmClip = MakeBgm();

        StartBgm();
    }

    private void StartBgm()
    {
        if (bgmClip == null || bgmSource == null) return;
        bgmSource.clip = bgmClip;
        if (bgmOn) bgmSource.Play();
    }

    // ---------- 给外部调用的静态接口 ----------

    public static void PlayClick()
    {
        if (Instance != null) Instance.Play(Instance.sfxClick, 0.5f);
    }

    public static void PlayBuild()
    {
        if (Instance != null) Instance.Play(Instance.sfxBuild, 0.8f);
    }

    public static void PlayUpgrade()
    {
        if (Instance != null) Instance.Play(Instance.sfxUpgrade, 0.8f);
    }

    public static void PlayAttack()
    {
        if (Instance == null || !Instance.sfxOn) return;

        // 同一时间只允许每 0.09 秒响一次，避免高频塔糊成噪音
        if (Time.unscaledTime - Instance.lastAttackTime < 0.09f) return;
        Instance.lastAttackTime = Time.unscaledTime;
        Instance.Play(Instance.sfxAttack, 0.25f);
    }

    public static void PlayDeath()
    {
        if (Instance != null) Instance.Play(Instance.sfxDeath, 0.5f);
    }

    public static void PlayWin()
    {
        if (Instance != null) Instance.Play(Instance.sfxWin, 0.9f);
    }

    public static void PlayLose()
    {
        if (Instance != null) Instance.Play(Instance.sfxLose, 0.9f);
    }

    /// <summary>供设置面板切换音效。</summary>
    public void SetSfx(bool on)
    {
        sfxOn = on;
    }

    /// <summary>供设置面板切换 BGM。</summary>
    public void SetBgm(bool on)
    {
        bgmOn = on;
        if (bgmSource == null) return;

        if (on && !bgmSource.isPlaying) bgmSource.Play();
        else if (!on && bgmSource.isPlaying) bgmSource.Pause();
    }

    private void Play(AudioClip clip, float volume)
    {
        if (!sfxOn || clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, volume);
    }

    // ---------- 音频合成 ----------

    private const int SampleRate = 44100;

    /// <summary>一个音高从 f0 滑到 f1 的短音，带淡入淡出包络。</summary>
    private AudioClip MakeTone(string name, float duration, float f0, float f1, float vol)
    {
        int count = Mathf.CeilToInt(SampleRate * duration);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float k = (float)i / count;

            float freq = Mathf.Lerp(f0, f1, k);
            float env = Mathf.Min(1f, k * 25f) * Mathf.Pow(1f - k, 2f);

            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * vol;
        }

        return CreateClip(name, data);
    }

    /// <summary>短促的噪声，用来当"发射"音。</summary>
    private AudioClip MakeNoise(string name, float duration, float vol, float lowpassCut)
    {
        int count = Mathf.CeilToInt(SampleRate * duration);
        float[] data = new float[count];

        System.Random rng = new System.Random(12345);
        float smooth = 0f;
        float a = Mathf.Clamp01(lowpassCut / SampleRate);

        for (int i = 0; i < count; i++)
        {
            float k = (float)i / count;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            smooth += a * (white - smooth);

            float env = Mathf.Pow(1f - k, 3f);
            data[i] = smooth * env * vol;
        }

        return CreateClip(name, data);
    }

    /// <summary>一串音符，用于胜利/失败提示。</summary>
    private AudioClip MakeArpeggio(string name, float[] notes, float noteLength)
    {
        int perNote = Mathf.CeilToInt(SampleRate * noteLength);
        int count = perNote * notes.Length;
        float[] data = new float[count];

        for (int n = 0; n < notes.Length; n++)
        {
            for (int i = 0; i < perNote; i++)
            {
                int idx = n * perNote + i;
                float t = (float)i / SampleRate;
                float k = (float)i / perNote;

                float env = Mathf.Min(1f, k * 30f) * Mathf.Pow(1f - k, 1.6f);
                data[idx] = Mathf.Sin(2f * Mathf.PI * notes[n] * t) * env * 0.45f;
            }
        }

        return CreateClip(name, data);
    }

    /// <summary>循环 BGM：一段缓慢的和弦琶音，8 秒一循环。</summary>
    private AudioClip MakeBgm()
    {
        float[] chord1 = { 130.81f, 196.00f, 261.63f }; // C
        float[] chord2 = { 110.00f, 164.81f, 220.00f }; // A
        float[] chord3 = { 87.31f, 174.61f, 261.63f };  // F
        float[] chord4 = { 98.00f, 146.83f, 196.00f };  // G

        float[][] chords = { chord1, chord2, chord3, chord4 };

        float barLength = 2f;
        int perBar = Mathf.CeilToInt(SampleRate * barLength);
        int count = perBar * chords.Length;
        float[] data = new float[count];

        for (int b = 0; b < chords.Length; b++)
        {
            float[] chord = chords[b];

            for (int i = 0; i < perBar; i++)
            {
                int idx = b * perBar + i;
                float t = (float)i / SampleRate;
                float k = (float)i / perBar;

                // 缓慢起伏的音量包络
                float env = Mathf.Sin(k * Mathf.PI) * 0.5f + 0.2f;

                float v = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    v += Mathf.Sin(2f * Mathf.PI * chord[c] * t + c * 0.7f);
                }

                data[idx] = (v / chord.Length) * env * 0.25f;
            }
        }

        return CreateClip("bgm", data);
    }

    private AudioClip CreateClip(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}