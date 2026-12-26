using UnityEngine;

/// <summary>复用场景监听器与框架音频缓存，合成短音效，按需载入本地音乐。</summary>
public partial class AudioManager
{
    #region 合成音效
    private const int MineRate = 24000;
    private const int SamplesPerMs = MineRate / 1000;

    /// <summary>只为音效枚举合成短音，音乐在首次开启庆祝时加载。</summary>
    public void PrepareMine(AudioListener listener)
    {
        _audioListener = listener;
        foreach (AudioEnum sound in System.Enum.GetValues(typeof(AudioEnum)))
        {
            if (AudioInfoCfg.GetItemData((long)sound)?.audio_type != (int)AuidoTypeEnum.Sound) continue;
            string key = $"{PathSound}/{sound}";
            if (!dicSoundData.ContainsKey(key)) dicSoundData[key] = Synthesize(sound);
        }
    }

    /// <summary>按框架音乐键缓存随游戏打包的片段，让循环与停止都在开关当帧生效。</summary>
    internal bool PrepareMineMusic(string name)
    {
        string key = $"{PathMusic}/{name}";
        if (dicMusicData.TryGetValue(key, out var cached) && cached) return true;
        var clip = LoadResourcesUtil.SyncLoadData<AudioClip>(name);
        if (!clip) return false;
        dicMusicData[key] = clip;
        return true;
    }

    /// <summary>一件事对应一段单声道采样，硬币碰撞与碎片弹落均在段内错开，保留框架限频。</summary>
    private static AudioClip Synthesize(AudioEnum sound)
    {
        float[] samples = sound switch
        {
            AudioEnum.MineCoin => CoinSamples(),
            AudioEnum.MineBreak => FractureSamples(),
            _ => NoteSamples(sound)
        };
        var clip = AudioClip.Create(sound.ToString(), samples.Length, 1, MineRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    /// <summary>保留普通落镐、点击短音和购买琶音的音高与包络。</summary>
    private static float[] NoteSamples(AudioEnum sound)
    {
        float[] notes = sound switch
        {
            AudioEnum.MineHit => new[] { 365f },
            AudioEnum.MineBuy => new[] { 523f, 659f, 784f, 1047f },
            _ => new[] { 660f }
        };
        bool stone = sound == AudioEnum.MineHit;
        const int delay = 1370;
        int length = (notes.Length - 1) * delay + MineRate / 7;
        var samples = new float[length];
        var random = new System.Random((int)sound);
        for (int n = 0; n < notes.Length; n++)
        {
            for (int i = 0; i < MineRate / 7; i++)
            {
                float t = i / (float)MineRate;
                float phase = 2f * Mathf.PI * notes[n] * t;
                float tone = Mathf.Sin(phase) + 0.26f * Mathf.Sin(phase * (stone ? 2.72f : 2f));
                if (stone) tone += ((float)random.NextDouble() - 0.5f) * 1.6f;
                samples[n * delay + i] += 0.28f * tone * Mathf.Min(1f, i / 24f) * Mathf.Exp((stone ? -56 : -34) * t);
            }
        }
        return samples;
    }
    #endregion

    #region 金币与碎矿
    /// <summary>两枚主币向上四度，前后穿插较轻的碰撞，最后只留下短暂的金属余响。</summary>
    private static float[] CoinSamples()
    {
        var samples = new float[236 * SamplesPerMs];
        var noise = new System.Random((int)AudioEnum.MineCoin);
        AddCoin(samples, noise, 0, 988f, 0.23f, 31f);
        AddCoin(samples, noise, 22, 1542f, 0.115f, 13f);
        AddCoin(samples, noise, 55, 1319f, 0.26f, 38f);
        AddCoin(samples, noise, 76, 1047f, 0.085f, 15f);
        return samples;
    }

    /// <summary>碰撞瞬间混入低八度和短擦音，非整数倍泛音模拟薄金属，微弱的近频振动产生拍音。</summary>
    private static void AddCoin(float[] samples, System.Random noise, int ms, float hz, float strength, float decay)
    {
        AddGrain(samples, noise, ms, 0.95f * strength, 2.3f);
        AddRing(samples, ms, hz * 0.5f, 0.48f * strength, 13f);
        AddRing(samples, ms, hz, strength, decay);
        AddRing(samples, ms, hz * 1.012f, 0.26f * strength, decay * 0.68f);
        AddRing(samples, ms, hz * 2.36f, 0.42f * strength, 13f);
        AddRing(samples, ms, hz * 3.91f, 0.21f * strength, 6f);
    }

    /// <summary>矿石先短促开裂，露出晶体亮音，随后大小碎粒不规则地弹落。</summary>
    private static float[] FractureSamples()
    {
        var samples = new float[190 * SamplesPerMs];
        var noise = new System.Random((int)AudioEnum.MineBreak);
        AddRing(samples, 0, 195f, 0.27f, 15f);
        AddRing(samples, 0, 472f, 0.17f, 7f);
        AddGrain(samples, noise, 0, 0.59f, 9f);
        AddGrain(samples, noise, 8, 0.49f, 6f);
        AddRing(samples, 8, 784f, 0.19f, 12f);
        AddRing(samples, 10, 2349f, 0.11f, 16f);
        AddRing(samples, 16, 1568f, 0.17f, 25f);
        AddRing(samples, 25, 3136f, 0.055f, 10f);

        // 碎片逐渐稀疏，短共振和颗粒声一起收弱。
        int ms = 12;
        for (int i = 0; i < 11; i++)
        {
            ms += noise.Next(3, 9) + i;
            float strength = 1f - 0.075f * i;
            AddGrain(samples, noise, ms, 0.38f * strength, 4.5f);
            AddRing(samples, ms, noise.Next(420, 1380), 0.16f * strength, 7f);
            AddRing(samples, ms, noise.Next(1700, 3800), 0.065f * strength, 4f);
        }
        return samples;
    }

    /// <summary>按毫秒偏移叠加快速起振、指数衰减的共鸣，末尾淡出以防截断爆音。</summary>
    private static void AddRing(float[] samples, int ms, float hz, float level, float decayMs)
    {
        int start = ms * SamplesPerMs;
        int count = Mathf.Min(samples.Length - start, Mathf.CeilToInt(6f * decayMs * SamplesPerMs));
        float falloff = Mathf.Exp(-1f / (SamplesPerMs * decayMs));
        float step = 2f * Mathf.PI * hz / MineRate;
        for (int i = 0; i < count; i++)
        {
            float fade = Mathf.Min(1f, i / 10f) * Mathf.Min(1f, (count - 1 - i) / 120f);
            samples[start + i] += level * fade * Mathf.Sin(step * i);
            level *= falloff;
        }
    }

    /// <summary>白噪声经过两级平滑取差，保留清脆的接触声并削弱高频嘶声和低频轰鸣。</summary>
    private static void AddGrain(float[] samples, System.Random noise, int ms, float level, float decayMs)
    {
        int start = ms * SamplesPerMs;
        int count = Mathf.Min(samples.Length - start, Mathf.CeilToInt(6f * decayMs * SamplesPerMs));
        float falloff = Mathf.Exp(-1f / (SamplesPerMs * decayMs));
        float fast = 0f, slow = 0f;
        for (int i = 0; i < count; i++)
        {
            fast += ((float)noise.NextDouble() * 2f - 1f - fast) * 0.64f;
            slow += (fast - slow) * 0.18f;
            samples[start + i] += (fast - slow) * level * Mathf.Min(1f, i / 5f);
            level *= falloff;
        }
    }
    #endregion
}

/// <summary>矿场声音统一走框架的音量缩放和同音效限频。</summary>
public partial class AudioHandler
{
    #region 矿场声音
    private bool mineSilent;
    private float musicScale = 1f;

    /// <summary>静音或零音量时跳过播放调度，有声时沿用框架的逐音效限频和配置倍率。</summary>
    public void PlaySound(AudioEnum sound)
    {
        if (mineSilent) return;
        PlaySound((long)sound, Vector3.zero, 1f, manager.audioSourceForSound);
    }

    /// <summary>循环本局庆祝曲，复用框架音乐通道和档内音量。静音时由场景时钟单独驱动舞步。</summary>
    internal AudioSource PlayMineMusic(AudioEnum music)
    {
        if (mineSilent) return null;
        var info = AudioInfoCfg.GetItemData((long)music);
        if (info?.audio_type != (int)AuidoTypeEnum.Music || !manager.PrepareMineMusic(info.name_res)) return null;
        musicScale = info.volume_scale > 0f ? info.volume_scale : 1f;
        PlayMusicForLoop((long)music, manager.audioSourceForSound.volume * musicScale);
        return manager.audioSourceForMusic;
    }

    /// <summary>同时更新播放开关与音效、音乐通道，静音时保留调节值。</summary>
    public void SetMineVolume(float volume, bool muted)
    {
        mineSilent = muted || volume <= 0f;
        var source = manager.audioSourceForSound;
        source.volume = volume;
        source.mute = muted;
        manager.audioSourceForMusic.volume = volume * musicScale;
        manager.audioSourceForMusic.mute = muted;
    }
    #endregion
}
