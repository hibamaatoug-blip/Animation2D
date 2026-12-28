// Assets/_Project/Scripts/AudioManager.cs
// Gestionnaire audio complet avec synthèse procédurale d'effets sonores et de musiques synthwave 8-bit.
// Auto-instancié avant le chargement des scènes (DontDestroyOnLoad).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    // ------------------------------------------------------------------
    //  Énumération des effets sonores
    // ------------------------------------------------------------------
    public enum SoundId
    {
        Eat,
        Hit,
        GameOver,
        Click,
        LevelComplete
    }

    // ------------------------------------------------------------------
    //  Singleton & Auto-initialisation
    // ------------------------------------------------------------------
    public static AudioManager Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("AudioManager");
            Instance = go.AddComponent<AudioManager>();
            DontDestroyOnLoad(go);
        }
    }

    // Sources audio internes
    private AudioSource _musicSource;
    private AudioSource _sfxSource;

    // Cache des clips audio générés ou chargés
    private readonly Dictionary<SoundId, AudioClip> _sfxClips = new Dictionary<SoundId, AudioClip>();
    private AudioClip _menuMusicClip;
    private AudioClip _gameMusicClip;
    private string _currentMusicTrack = "";

    // Coroutine d'atténuation (ducking)
    private Coroutine _duckCoroutine;

    // Avertissement unique pour l'AudioListener
    private static bool _listenerWarningShown = false;

    // Constante fréquence d'échantillonnage
    private const int SampleRate = 44100;

    // ------------------------------------------------------------------
    //  Volumes & Propriétés publiques
    // ------------------------------------------------------------------
    private float _musicVolume = 0.5f;
    private float _sfxVolume = 0.8f;

    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            _musicVolume = Mathf.Clamp01(value);
            if (_musicSource != null) _musicSource.volume = _musicVolume;
            PlayerPrefs.SetFloat("MusicVolume", _musicVolume);
            PlayerPrefs.Save();
        }
    }

    public float SfxVolume
    {
        get => _sfxVolume;
        set
        {
            _sfxVolume = Mathf.Clamp01(value);
            if (_sfxSource != null) _sfxSource.volume = _sfxVolume;
            PlayerPrefs.SetFloat("SfxVolume", _sfxVolume);
            PlayerPrefs.Save();
        }
    }

    public void SetMusicVolume(float volume) => MusicVolume = volume;
    public void SetSfxVolume(float volume) => SfxVolume = volume;

    // ------------------------------------------------------------------
    //  Cycle de vie Unity
    // ------------------------------------------------------------------
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Lecture des préférences sauvegardées
        _musicVolume = PlayerPrefs.GetFloat("MusicVolume", 0.5f);
        _sfxVolume = PlayerPrefs.GetFloat("SfxVolume", 0.8f);

        // Création des AudioSources
        _musicSource = gameObject.AddComponent<AudioSource>();
        _musicSource.loop = true;
        _musicSource.playOnAwake = false;
        _musicSource.volume = _musicVolume;

        _sfxSource = gameObject.AddComponent<AudioSource>();
        _sfxSource.loop = false;
        _sfxSource.playOnAwake = false;
        _sfxSource.volume = _sfxVolume;

        // Pré-génération / chargement des clips
        PreloadAllClips();

        // Abonnement au changement de scène
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        CheckAudioListener();
        UpdateMusicForScene(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    // ------------------------------------------------------------------
    //  Gestion de la musique selon la scène
    // ------------------------------------------------------------------
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CheckAudioListener();
        RestoreMusicVolume();
        UpdateMusicForScene(scene.name);
    }

    private void UpdateMusicForScene(string sceneName)
    {
        bool isMenu = (sceneName == "MainMenu" || sceneName == "LevelSelect");
        string targetTrack = isMenu ? "Menu" : "Game";

        // Si la bonne musique joue déjà, ne pas la relancer
        if (_currentMusicTrack == targetTrack && _musicSource.isPlaying) return;

        _currentMusicTrack = targetTrack;
        AudioClip clipToPlay = isMenu ? _menuMusicClip : _gameMusicClip;

        if (clipToPlay != null)
        {
            _musicSource.clip = clipToPlay;
            _musicSource.volume = _musicVolume;
            _musicSource.Play();
        }
    }

    // ------------------------------------------------------------------
    //  API publique statique : Jouer un son (null-safe)
    // ------------------------------------------------------------------
    public static void Play(SoundId id)
    {
        if (Instance == null) return;
        Instance.PlaySoundInternal(id);
    }

    private void PlaySoundInternal(SoundId id)
    {
        if (_sfxSource == null) return;

        if (!_sfxClips.TryGetValue(id, out AudioClip clip) || clip == null)
        {
            clip = GetOrCreateSFX(id);
            _sfxClips[id] = clip;
        }

        if (clip == null) return;

        // Variation aléatoire de pitch (±5 %) sur Eat pour éviter la monotonie
        if (id == SoundId.Eat)
        {
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
        }
        else
        {
            _sfxSource.pitch = 1f;
        }

        _sfxSource.PlayOneShot(clip, _sfxVolume);
    }

    // ------------------------------------------------------------------
    //  Ducking : Réduction douce du volume de la musique (Game Over)
    // ------------------------------------------------------------------
    public static void DuckMusic()
    {
        if (Instance == null) return;
        Instance.StartDucking();
    }

    private void StartDucking()
    {
        if (_duckCoroutine != null) StopCoroutine(_duckCoroutine);
        _duckCoroutine = StartCoroutine(DuckMusicRoutine());
    }

    private IEnumerator DuckMusicRoutine()
    {
        if (_musicSource == null) yield break;

        float startVol = _musicSource.volume;
        float targetVol = _musicVolume * 0.30f; // Baisse à 30 %
        float elapsed = 0f;
        float duration = 0.5f;

        // Utilise Time.unscaledDeltaTime pour fonctionner même si Time.timeScale = 0
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _musicSource.volume = Mathf.Lerp(startVol, targetVol, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _musicSource.volume = targetVol;
        _duckCoroutine = null;
    }

    private void RestoreMusicVolume()
    {
        if (_duckCoroutine != null)
        {
            StopCoroutine(_duckCoroutine);
            _duckCoroutine = null;
        }
        if (_musicSource != null)
        {
            _musicSource.volume = _musicVolume;
        }
    }

    // ------------------------------------------------------------------
    //  Vérification de l'AudioListener
    // ------------------------------------------------------------------
    private void CheckAudioListener()
    {
        if (_listenerWarningShown) return;

        if (FindAnyObjectByType<AudioListener>() == null)
        {
            Debug.LogWarning("[AudioManager] Aucun AudioListener trouvé dans la scène. Les sons pourraient ne pas être entendus.");
            _listenerWarningShown = true;
        }
    }

    // ------------------------------------------------------------------
    //  Chargement des clips (Resources d'abord, synthèse par code sinon)
    //  Explication : Pour chaque ressource sonore, on teste d'abord si un
    //  fichier physique correspondant existe dans le dossier Resources/Audio.
    //  Si oui, ce fichier est utilisé prioritairement. Sinon, un algorithme
    //  de synthèse génère la forme d'onde voulue directement en mémoire.
    // ------------------------------------------------------------------
    private void PreloadAllClips()
    {
        foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
        {
            _sfxClips[id] = GetOrCreateSFX(id);
        }

        _menuMusicClip = GetOrCreateMusic("Audio/music_menu", "MenuMusic", GenerateMenuMusic);
        _gameMusicClip = GetOrCreateMusic("Audio/music_game", "GameMusic", GenerateGameMusic);
    }

    private AudioClip GetOrCreateSFX(SoundId id)
    {
        string path = id switch
        {
            SoundId.Eat => "Audio/eat",
            SoundId.Hit => "Audio/hit",
            SoundId.GameOver => "Audio/gameover",
            SoundId.Click => "Audio/click",
            SoundId.LevelComplete => "Audio/levelcomplete",
            _ => ""
        };

        // 1. Remplacement par de vrais fichiers si présents dans Resources/Audio/
        if (!string.IsNullOrEmpty(path))
        {
            AudioClip loaded = Resources.Load<AudioClip>(path);
            if (loaded != null) return loaded;
        }

        // 2. Génération procédurale par code
        return id switch
        {
            SoundId.Eat => GenerateEatClip(),
            SoundId.Hit => GenerateHitClip(),
            SoundId.GameOver => GenerateGameOverClip(),
            SoundId.Click => GenerateClickClip(),
            SoundId.LevelComplete => GenerateLevelCompleteClip(),
            _ => null
        };
    }

    private AudioClip GetOrCreateMusic(string resourcePath, string clipName, System.Func<AudioClip> generator)
    {
        AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
        if (loaded != null) return loaded;
        return generator();
    }

    // ==================================================================
    //  GÉNÉRATEURS D'EFFETS SONORES (SYNTHÈSE PAR CODE)
    // ==================================================================

    // 1. Eat : Deux notes montantes rapides en onde carrée (~0.12 s)
    private AudioClip GenerateEatClip()
    {
        float duration = 0.12f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        float freq1 = 660f; // Mi5
        float freq2 = 990f; // Si5
        int half = numSamples / 2;

        for (int i = 0; i < numSamples; i++)
        {
            float t = (float)i / SampleRate;
            float freq = (i < half) ? freq1 : freq2;
            int noteIndex = (i < half) ? i : i - half;
            int noteLen = (i < half) ? half : numSamples - half;

            // Enveloppe d'attaque et de fin de chaque note pour éviter les clics
            float env = 1f;
            int fadeLen = Mathf.RoundToInt(SampleRate * 0.006f);
            if (noteIndex < fadeLen) env = (float)noteIndex / fadeLen;
            else if (noteIndex > noteLen - fadeLen) env = (float)(noteLen - noteIndex) / fadeLen;

            // Onde carrée douce
            float phase = (t * freq) % 1f;
            float wave = (phase < 0.5f) ? 1f : -1f;

            samples[i] = wave * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create("Eat_SFX", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 2. Hit : Bruit blanc + chute rapide de fréquence en dents de scie (~0.35 s)
    private AudioClip GenerateHitClip()
    {
        float duration = 0.35f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        float phase = 0f;

        for (int i = 0; i < numSamples; i++)
        {
            float normTime = (float)i / numSamples;
            // Chute de fréquence de 280 Hz à 45 Hz
            float freq = Mathf.Lerp(280f, 45f, normTime * normTime);

            phase += freq / SampleRate;
            if (phase > 1f) phase -= 1f;

            // Dents de scie + bruit blanc
            float saw = 2f * phase - 1f;
            float noise = Random.Range(-1f, 1f);
            float wave = Mathf.Lerp(saw, noise, 0.40f);

            // Enveloppe décroissante exponentielle
            float env = Mathf.Exp(-normTime * 7f);
            if (i < 80) env *= (float)i / 80f; // Anti-clic au tout début

            samples[i] = wave * env * 0.45f;
        }

        AudioClip clip = AudioClip.Create("Hit_SFX", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 3. GameOver : 4 notes descendantes en onde triangle (~1.2 s)
    private AudioClip GenerateGameOverClip()
    {
        float duration = 1.2f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        float[] freqs = { 349.23f, 311.13f, 261.63f, 196.00f }; // Fa4, Mib4, Do4, Sol3
        int noteSamples = numSamples / freqs.Length;

        for (int i = 0; i < numSamples; i++)
        {
            int noteIdx = Mathf.Min(i / noteSamples, freqs.Length - 1);
            int localI = i - noteIdx * noteSamples;
            float t = (float)i / SampleRate;

            float phase = (t * freqs[noteIdx]) % 1f;
            // Onde triangle
            float tri = 4f * Mathf.Abs(phase - 0.5f) - 1f;

            // Enveloppe douce de chaque note
            float normNote = (float)localI / noteSamples;
            float env = Mathf.Sin(normNote * Mathf.PI);

            samples[i] = tri * env * 0.45f;
        }

        AudioClip clip = AudioClip.Create("GameOver_SFX", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 4. Click : Bip court et aigu en onde carrée (~0.06 s)
    private AudioClip GenerateClickClip()
    {
        float duration = 0.06f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        float freq = 1200f; // Bip aigu 1.2 kHz

        for (int i = 0; i < numSamples; i++)
        {
            float t = (float)i / SampleRate;
            float phase = (t * freq) % 1f;
            float wave = (phase < 0.5f) ? 1f : -1f;

            // Enveloppe courte percussive
            float env = 1f - ((float)i / numSamples);
            if (i < 40) env *= (float)i / 40f; // Anti-clic

            samples[i] = wave * env * 0.25f;
        }

        AudioClip clip = AudioClip.Create("Click_SFX", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 5. LevelComplete : Arpège montant de 4 notes (~0.8 s)
    private AudioClip GenerateLevelCompleteClip()
    {
        float duration = 0.8f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.50f }; // Do5, Mi5, Sol5, Do6
        int noteSamples = numSamples / freqs.Length;

        for (int i = 0; i < numSamples; i++)
        {
            int noteIdx = Mathf.Min(i / noteSamples, freqs.Length - 1);
            int localI = i - noteIdx * noteSamples;
            float t = (float)i / SampleRate;

            float phase = (t * freqs[noteIdx]) % 1f;
            // Mélange onde carrée et triangle pour un son arcade brillant
            float sqr = (phase < 0.5f) ? 1f : -1f;
            float tri = 4f * Mathf.Abs(phase - 0.5f) - 1f;
            float wave = Mathf.Lerp(sqr, tri, 0.4f);

            float normNote = (float)localI / noteSamples;
            float env = Mathf.Sin(normNote * Mathf.PI);

            samples[i] = wave * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create("LevelComplete_SFX", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // ==================================================================
    //  GÉNÉRATEURS DE MUSIQUE SYNTHWAVE (BOUCLE PARFAITE SANS CLIC)
    // ==================================================================

    // Musique Menu : Calme (~90 BPM), basse douce + nappe lente (~16 s en boucle parfaite)
    private AudioClip GenerateMenuMusic()
    {
        // 90 BPM -> 1 temps = 0.6667 s. 16 s = exactement 24 temps (6 mesures à 4/4)
        float duration = 16.0f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        // Accords de la nappe (Am -> F -> C -> G, 4 s chacun)
        float[] bassNotes = { 110f, 87.31f, 130.81f, 98f }; // La2, Fa2, Do3, Sol2
        float[][] chordPads = {
            new[] { 220f, 261.63f, 329.63f }, // La3, Do4, Mi4 (Am)
            new[] { 174.61f, 220f, 261.63f }, // Fa3, La3, Do4 (F)
            new[] { 261.63f, 329.63f, 392f }, // Do4, Mi4, Sol4 (C)
            new[] { 196f, 246.94f, 293.66f }  // Sol3, Si3, Ré4 (G)
        };

        for (int i = 0; i < numSamples; i++)
        {
            float t = (float)i / SampleRate;
            int section = Mathf.Clamp(Mathf.FloorToInt(t / 4f), 0, 3);
            float sectionT = (t % 4f) / 4f;

            // 1. Basse douce (onde sinusoïdale pure avec légère impulsion)
            float bassFreq = bassNotes[section];
            float bassPulse = Mathf.Sin(2f * Mathf.PI * (t % 0.6667f) / 0.6667f);
            float bass = Mathf.Sin(2f * Mathf.PI * bassFreq * t) * (0.25f + 0.10f * Mathf.Max(0f, bassPulse));

            // 2. Nappe lente (accords de 3 notes en onde sinusoïdale chaude avec enveloppe de fondu)
            float pad = 0f;
            float[] chord = chordPads[section];
            float padEnv = Mathf.Sin(sectionT * Mathf.PI); // Enveloppe douce par mesure

            for (int c = 0; c < chord.Length; c++)
            {
                // Légère modulation de phase pour effet chorus néon
                float detune = 1f + 0.0015f * Mathf.Sin(2f * Mathf.PI * 0.4f * t + c);
                pad += Mathf.Sin(2f * Mathf.PI * chord[c] * detune * t);
            }
            pad = (pad / chord.Length) * padEnv * 0.20f;

            // Raccordement parfait de la boucle (fondu enchaîné aux extrémités sur 80 ms)
            float total = bass + pad;
            float loopFade = 1f;
            int edgeSamples = Mathf.RoundToInt(SampleRate * 0.08f);
            if (i < edgeSamples) loopFade = (float)i / edgeSamples;
            else if (i > numSamples - edgeSamples) loopFade = (float)(numSamples - i) / edgeSamples;

            samples[i] = total * loopFade * 0.45f;
        }

        AudioClip clip = AudioClip.Create("MenuMusic", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // Musique Game : Énergique (~120 BPM), ligne de basse en croches + arpège carré aigu (~16 s en boucle)
    private AudioClip GenerateGameMusic()
    {
        // 120 BPM -> 1 temps = 0.5 s. 16 s = exactement 32 temps (8 mesures complètes à 4/4)
        float duration = 16.0f;
        int numSamples = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[numSamples];

        // Ligne de basse par tranche de 4 secondes (Am -> F -> G -> Em)
        float[] bassRoots = { 110f, 87.31f, 98f, 82.41f }; // La2, Fa2, Sol2, Mi2

        // Motif d'arpèges en doubles-croches (16 notes par mesure de 2 s)
        float[] arpeggioPattern = { 440f, 523.25f, 659.25f, 523.25f, 783.99f, 659.25f, 523.25f, 659.25f };

        for (int i = 0; i < numSamples; i++)
        {
            float t = (float)i / SampleRate;
            int bar4 = Mathf.Clamp(Mathf.FloorToInt(t / 4f), 0, 3);

            // 1. Basse en croches (toutes les 0.25 s)
            float eighthTime = t % 0.25f;
            float bassEnv = Mathf.Exp(-eighthTime * 14f); // Décroissance percussive
            float bassFreq = bassRoots[bar4];
            float bassPhase = (t * bassFreq) % 1f;
            float bassSaw = 2f * bassPhase - 1f; // Dents de scie synthwave
            float bass = bassSaw * bassEnv * 0.22f;

            // 2. Arpège aigu en onde carrée (toutes les 0.125 s = doubles-croches)
            int arpIdx = Mathf.FloorToInt(t / 0.125f) % arpeggioPattern.Length;
            float arpFreq = arpeggioPattern[arpIdx];
            float arpPhase = (t * arpFreq) % 1f;
            float arpSqr = (arpPhase < 0.5f) ? 1f : -1f;
            float arpEnv = Mathf.Exp(-(t % 0.125f) * 18f);
            float arp = arpSqr * arpEnv * 0.08f;

            // 3. Beat synthétisé minimaliste (Kick sur temps 1 & 3, Snare sur 2 & 4)
            float beatT = t % 0.5f;
            int beatIndex = Mathf.FloorToInt(t / 0.5f) % 2; // 0 = temps fort, 1 = contre-temps
            float drum = 0f;

            if (beatIndex == 0) // Kick
            {
                float kickFreq = Mathf.Lerp(120f, 35f, Mathf.Clamp01(beatT * 18f));
                drum = Mathf.Sin(2f * Mathf.PI * kickFreq * beatT) * Mathf.Exp(-beatT * 22f) * 0.28f;
            }
            else // Snare / Clap rétro
            {
                drum = Random.Range(-1f, 1f) * Mathf.Exp(-beatT * 18f) * 0.12f;
            }

            float total = bass + arp + drum;

            // Raccordement aux extrémités (loop seamless sans clic)
            float loopFade = 1f;
            int edgeSamples = Mathf.RoundToInt(SampleRate * 0.05f);
            if (i < edgeSamples) loopFade = (float)i / edgeSamples;
            else if (i > numSamples - edgeSamples) loopFade = (float)(numSamples - i) / edgeSamples;

            samples[i] = total * loopFade * 0.45f;
        }

        AudioClip clip = AudioClip.Create("GameMusic", numSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
