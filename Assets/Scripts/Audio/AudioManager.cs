using UnityEngine;

namespace EchoRun
{
    /// <summary>Sound effects, in the order of AudioManager's clip array (file names in Assets/Audio/Sfx).</summary>
    public enum Sfx
    {
        Tap,
        Cell,
        EchoCollect,
        Tick,
        EchoArrive,
        Death,
        ShieldGain,
        ShieldBreak,
        NewBest,
        Unlock,
        Go,
        OrbSpawn,
        Freeze,
        Ghost,
        Magnet,
        ScoreDouble,
        Ally,
        SlowTime,
    }

    /// <summary>Adaptive music stems (equal-length loops, all playing in sync; only their volumes change).</summary>
    public enum MusicLayer
    {
        Pad,
        Bass,
        Drums,
        Arp,
    }

    /// <summary>
    /// Owns all sound: reacts to game events with effects (pickups, the echo's arrival countdown and whoosh,
    /// power-up voices, shield, death, new best) and mixes the adaptive synthwave stems by run intensity.
    /// Pausing muffles the music (low-pass); slow motion lowers its pitch. Ticked by GameManager on unscaled
    /// time. Volumes come from SettingsStore.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Tooltip("One clip per Sfx value, in enum order.")]
        [SerializeField] private AudioClip[] sfxClips;
        [Tooltip("One loop per MusicLayer value, in enum order. All must have the same length.")]
        [SerializeField] private AudioClip[] musicClips;
        [SerializeField] private int voices = 10;
        [Tooltip("Mix level of each music layer at full intensity (MusicLayer order).")]
        [SerializeField] private float[] layerLevels = { 0.5f, 0.55f, 0.6f, 0.32f };
        [Tooltip("Seconds of survival for the music to reach full intensity (matches the background).")]
        [SerializeField] private float rampSeconds = 90f;
        [SerializeField] private float pausedCutoff = 650f;
        [Tooltip("Consecutive energy cells within this many seconds raise the pickup pitch.")]
        [SerializeField] private float comboWindow = 1.6f;

        // Relative loudness of each effect (Sfx order).
        private static readonly float[] SfxLevels =
        {
            0.45f, 0.55f, 0.65f, 0.5f, 0.9f, 0.95f, 0.6f, 0.8f, 0.75f, 0.65f, 0.6f, 0.3f,
            0.7f, 0.7f, 0.6f, 0.6f, 0.65f, 0.7f,
        };

        private GameManager game;
        private AudioSource[] sources;
        private int nextVoice;
        private AudioSource[] music;
        private AudioLowPassFilter[] filters;
        private float[] layerVolumes;
        private float cutoff = 22000f;
        private int echoCountShown;
        private int resumeCountShown;
        private EchoPhase lastEchoPhase;
        private RunState lastState;
        private int combo;
        private float lastCellTime = -10f;
        private float newBestAt = -1f;
        private float unlockAt = -1f;
        private float clock;
        private float lastPreviewAt = -1f;
        private float previewedVolume = -1f;
        private readonly int[] playCounts = new int[System.Enum.GetValues(typeof(Sfx)).Length];

        /// <summary>Last effect played and how many have played (for tests; real output can't be checked in batch mode).</summary>
        public Sfx LastSfx { get; private set; }
        public int SfxCount { get; private set; }
        public float LastSfxPitch { get; private set; }

        /// <summary>How many times an effect has played since load (for tests).</summary>
        public int TimesPlayed(Sfx sfx) => playCounts[(int)sfx];

        public float LayerVolume(MusicLayer layer) => layerVolumes[(int)layer];
        public float MusicCutoff => cutoff;
        public float MusicPitch => music[0].pitch;

        public void Initialize(GameManager gameManager)
        {
            game = gameManager;
            sources = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].spatialBlend = 0f;
            }

            music = new AudioSource[musicClips.Length];
            filters = new AudioLowPassFilter[musicClips.Length];
            layerVolumes = new float[musicClips.Length];
            double start = AudioSettings.dspTime + 0.2;
            for (int i = 0; i < musicClips.Length; i++)
            {
                var holder = new GameObject("Music " + (MusicLayer)i);
                holder.transform.SetParent(transform, false);
                music[i] = holder.AddComponent<AudioSource>();
                music[i].clip = musicClips[i];
                music[i].loop = true;
                music[i].playOnAwake = false;
                music[i].volume = 0f;
                music[i].priority = 0;
                filters[i] = holder.AddComponent<AudioLowPassFilter>();
                filters[i].cutoffFrequency = cutoff;
                // Scheduled together so the stems stay sample-aligned for the whole session.
                music[i].PlayScheduled(start);
            }

            game.PickupCollected += OnPickupCollected;
            game.NewBestReached += OnNewBestReached;
            game.StateChanged += OnStateChanged;
            game.Collectibles.Spawned += OnSpawned;
            game.PowerUps.Activated += OnPowerUpActivated;
            game.PowerUps.ShieldGained += OnShieldGained;
            game.PowerUps.ShieldUsed += OnShieldUsed;
            game.Swarm.EchoSpawned += OnSwarmEchoSpawned;
            game.Swarm.EchoActivated += OnSwarmEchoActivated;
            game.Swarm.NearMiss += OnNearMiss;
            game.Swarm.EchoCleared += OnEchoCleared;
            game.Progression.AchievementUnlocked += OnAchievement;
            ShopController.Purchased += OnPurchased;
            NeonButtonFx.Pressed += OnButtonPressed;
            SettingsStore.Changed += OnSettingsChanged;
            lastState = game.State;
            previewedVolume = SettingsStore.SfxVolume;
        }

        private void OnDestroy()
        {
            NeonButtonFx.Pressed -= OnButtonPressed;
            ShopController.Purchased -= OnPurchased;
            SettingsStore.Changed -= OnSettingsChanged;
            if (game != null)
            {
                game.PickupCollected -= OnPickupCollected;
                game.NewBestReached -= OnNewBestReached;
                game.StateChanged -= OnStateChanged;
                game.Collectibles.Spawned -= OnSpawned;
                game.PowerUps.Activated -= OnPowerUpActivated;
                game.PowerUps.ShieldGained -= OnShieldGained;
                game.PowerUps.ShieldUsed -= OnShieldUsed;
                game.Swarm.EchoSpawned -= OnSwarmEchoSpawned;
                game.Swarm.EchoActivated -= OnSwarmEchoActivated;
                game.Swarm.NearMiss -= OnNearMiss;
                game.Swarm.EchoCleared -= OnEchoCleared;
                game.Progression.AchievementUnlocked -= OnAchievement;
            }
        }

        public void Play(Sfx sfx, float pitch = 1f, float volume = 1f)
        {
            int index = (int)sfx;
            LastSfx = sfx;
            LastSfxPitch = pitch;
            SfxCount++;
            playCounts[index]++;
            if (sfxClips == null || index >= sfxClips.Length || sfxClips[index] == null)
            {
                return;
            }

            AudioSource source = sources[nextVoice];
            nextVoice = (nextVoice + 1) % sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(sfxClips[index], SfxLevels[index] * volume * SettingsStore.SfxVolume);
        }

        public void Tick(float unscaledDeltaTime)
        {
            clock += unscaledDeltaTime;
            EchoCues();
            ResumeCountdown();
            PendingStings();
            Music(unscaledDeltaTime);
        }

        // 3-2-1 ticks rising in pitch before the echo appears, then the whoosh as it does.
        private void EchoCues()
        {
            float remaining = game.Config.echoDelay - game.ElapsedTime;
            bool classic = game.Mode == GameMode.Classic;
            int count = classic && game.State == RunState.Playing && remaining > 0f && remaining <= 3f ? Mathf.CeilToInt(remaining) : 0;
            if (count != echoCountShown && count > 0)
            {
                Play(Sfx.Tick, 1f + (3 - count) * 0.12f);
            }

            echoCountShown = count;

            EchoPhase phase = game.Echo.Phase;
            if (phase == EchoPhase.Active && lastEchoPhase != EchoPhase.Active && game.IsRunActive)
            {
                Play(Sfx.EchoArrive);
            }

            lastEchoPhase = phase;
        }

        private void ResumeCountdown()
        {
            int count = game.State == RunState.Resuming ? Mathf.CeilToInt(game.ResumeCountdownRemaining) : 0;
            if (count != resumeCountShown && count > 0)
            {
                Play(Sfx.Tick, 0.9f + (3 - Mathf.Min(count, 3)) * 0.1f);
            }

            resumeCountShown = count;
        }

        // The game-over stings line up with the panel appearing.
        private void PendingStings()
        {
            if (newBestAt >= 0f && clock >= newBestAt)
            {
                newBestAt = -1f;
                Play(Sfx.NewBest);
            }

            if (unlockAt >= 0f && clock >= unlockAt)
            {
                unlockAt = -1f;
                Play(Sfx.Unlock);
            }
        }

        private void Music(float dt)
        {
            float intensity = Mathf.Clamp01(game.ElapsedTime / rampSeconds);
            for (int i = 0; i < music.Length; i++)
            {
                float target = LayerTarget((MusicLayer)i, intensity) * layerLevels[i] * SettingsStore.MusicVolume;
                layerVolumes[i] = Mathf.MoveTowards(layerVolumes[i], target, dt * 0.7f);
                music[i].volume = layerVolumes[i];
            }

            bool muffled = game.State == RunState.Paused || game.State == RunState.Resuming;
            float targetCutoff = muffled ? pausedCutoff : 22000f;
            cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(cutoff), Mathf.Log(targetCutoff), 1f - Mathf.Exp(-dt * 8f)));

            // Slow motion (death, Slow Time) bends the music down like a tape; pause leaves the pitch alone.
            float pitch = muffled ? 1f : Mathf.Lerp(0.7f, 1f, Time.timeScale);
            for (int i = 0; i < music.Length; i++)
            {
                filters[i].cutoffFrequency = cutoff;
                music[i].pitch = pitch;
            }
        }

        private float LayerTarget(MusicLayer layer, float intensity)
        {
            RunState state = game.State;
            if (state == RunState.Menu)
            {
                return layer == MusicLayer.Pad ? 1f : layer == MusicLayer.Arp ? 0.35f : 0f;
            }

            if (state == RunState.GameOver)
            {
                return layer == MusicLayer.Pad ? 0.8f : 0f;
            }

            switch (layer)
            {
                case MusicLayer.Pad:
                case MusicLayer.Bass:
                    return 1f;
                case MusicLayer.Drums:
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.18f, intensity));
                default:
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.45f, intensity));
            }
        }

        private void OnPickupCollected(Collectible pickup, bool byEcho, int points)
        {
            if (pickup.Type == CollectibleType.PowerUp)
            {
                return; // the power-up's own voice plays from Activated
            }

            if (byEcho)
            {
                // The echo sounds like you: your pickup sound, delayed, lower and ghostly.
                Play(Sfx.EchoCollect, Random.Range(0.97f, 1.03f));
                return;
            }

            float now = clock;
            combo = now - lastCellTime <= comboWindow ? Mathf.Min(combo + 1, 7) : 0;
            lastCellTime = now;
            Play(Sfx.Cell, Mathf.Pow(2f, combo / 12f) * Random.Range(0.99f, 1.01f));
        }

        private void OnNewBestReached()
        {
            Play(Sfx.NewBest, 1f, 0.7f);
        }

        private void OnSpawned(Collectible pickup)
        {
            if (pickup.Type == CollectibleType.PowerUp)
            {
                Play(Sfx.OrbSpawn);
            }
        }

        private void OnPowerUpActivated(PowerUpType type)
        {
            switch (type)
            {
                case PowerUpType.EchoFreeze:
                    Play(Sfx.Freeze);
                    break;
                case PowerUpType.GhostEcho:
                    Play(Sfx.Ghost);
                    break;
                case PowerUpType.Magnet:
                    Play(Sfx.Magnet);
                    break;
                case PowerUpType.ScoreDouble:
                    Play(Sfx.ScoreDouble);
                    break;
                case PowerUpType.EchoAlly:
                    Play(Sfx.Ally);
                    break;
                case PowerUpType.SlowTime:
                    Play(Sfx.SlowTime);
                    break;
            }
        }

        // Swarm: a soft tick when a new echo starts its warning, then a lighter whoosh when it appears.
        private void OnSwarmEchoSpawned(EchoPlayback echo)
        {
            Play(Sfx.Tick, 1.25f, 0.8f);
        }

        private void OnSwarmEchoActivated(EchoPlayback echo)
        {
            Play(Sfx.EchoArrive, 1.1f, 0.6f);
        }

        private void OnNearMiss()
        {
            Play(Sfx.Tick, 1.7f, 0.8f);
        }

        private void OnEchoCleared(Vector2 position)
        {
            Play(Sfx.Ghost);
        }

        private void OnAchievement(Achievement achievement)
        {
            Play(Sfx.Unlock);
        }

        private void OnPurchased(CosmeticItem item)
        {
            Play(Sfx.ScoreDouble);
        }

        private void OnShieldGained()
        {
            Play(Sfx.ShieldGain);
        }

        private void OnShieldUsed()
        {
            Play(Sfx.ShieldBreak);
        }

        private void OnButtonPressed()
        {
            Play(Sfx.Tap);
        }

        // Dragging the sound slider previews the new volume (other settings, such as placing the stick, stay quiet).
        private void OnSettingsChanged()
        {
            float volume = SettingsStore.SfxVolume;
            if (Mathf.Approximately(volume, previewedVolume))
            {
                return;
            }

            bool first = previewedVolume < 0f;
            previewedVolume = volume;
            if (!first && clock - lastPreviewAt > 0.12f && sources != null)
            {
                lastPreviewAt = clock;
                Play(Sfx.Tap, 1.2f);
            }
        }

        private void OnStateChanged(RunState state)
        {
            bool newRun = state == RunState.Playing && lastState != RunState.Resuming;
            if (newRun)
            {
                combo = 0;
                echoCountShown = 0;
                lastEchoPhase = EchoPhase.Hidden;
            }

            if (state == RunState.Playing && lastState == RunState.Resuming)
            {
                Play(Sfx.Go);
            }

            if (state == RunState.GameOver)
            {
                Play(Sfx.Death);
                newBestAt = game.IsNewBest && game.Score > 0 ? clock + 0.9f : -1f;
                unlockAt = game.NewlyUnlocked.HasValue ? clock + (newBestAt >= 0f ? 1.6f : 0.9f) : -1f;
            }
            else
            {
                newBestAt = -1f;
                unlockAt = -1f;
            }

            lastState = state;
        }
    }
}
