using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Audio
{
    /// <summary>
    /// The sounds that troops make in battle.
    /// </summary>
    public enum CombatSound
    {
        Sword, Axe, Hammer, Scythe, Spear, SpearThrow, Punch, Claw, Slam, Bite, Daggers, Whirl, Gore, Staff, Whip, CrossbowShot, TubeShot, MagicShot, MagicHit, BowDraw, BowShot, ArrowHit, FireBreath, AcidBreath, PrismaticBreath,
        HitFlesh, HitArmor, HitBone, HitStone, HitWood, HitSpirit, // In the order of BodyKind
        FallFlesh, FallArmor, FallBone, FallStone, FallWood, FallSpirit,
        StepSoft, StepArmor, StepBone, StepHeavy, StepWood, StepRobe, Hooves, Paws, WingFlap, Glide
    }

    /// <summary>
    /// Centralized Audio Manager controlling combat SFX (Melee, Ranged, Retaliation, Hits, UI)
    /// and Background Music (BGM) playlist auto-cycling.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource moveSource;

        [Header("Combat Sound Effects")]
        [SerializeField] private AudioClip meleeSound;
        [SerializeField] private AudioClip rangedSound;
        [SerializeField] private AudioClip retaliationSound;
        [SerializeField] private AudioClip moveSound;
        [SerializeField] private AudioClip hitSound;
        [SerializeField] private AudioClip deathSound;
        [SerializeField] private AudioClip buttonClickSound;
        [SerializeField] private AudioClip victorySound;
        [SerializeField] private AudioClip defeatSound;
        [SerializeField] private AudioClip pickupNotificationSound;

        [Header("SFX Timing Offsets (Seconds Delay)")]
        [SerializeField] private float meleeSoundDelay = 0.0f;
        [SerializeField] private float rangedSoundDelay = 0.0f;
        [SerializeField] private float retaliationSoundDelay = 0.0f;
        [SerializeField] private float moveSoundDelay = 0.0f;
        [SerializeField] private float hitSoundDelay = 0.0f;
        [SerializeField] private float deathSoundDelay = 0.0f;
        [SerializeField] private float buttonClickSoundDelay = 0.0f;

        [Header("Background Music Playlists")]
        [SerializeField] private List<AudioClip> worldMapPlaylist = new List<AudioClip>();
        [SerializeField] private List<AudioClip> combatPlaylist = new List<AudioClip>();
        [SerializeField] private List<AudioClip> bgmPlaylist = new List<AudioClip>();
        [SerializeField] private AudioClip worldMapMusic;
        [SerializeField] private AudioClip combatMusic;
        [SerializeField] private AudioClip challengeCombatMusic;
        [SerializeField] private float fadeDuration = 0.8f;
        [SerializeField] private bool shufflePlaylist = false;
        [SerializeField] private bool loopSingleTrack = false;
        [SerializeField] [Range(0f, 1f)] private float sfxVolume = 1.0f;
        [SerializeField] [Range(0f, 1f)] private float bgmVolume = 0.5f;

        private int _currentTrackIndex = -1;
        private Coroutine _playlistCoroutine;
        private Coroutine _fadeCoroutine;
        private Coroutine _moveDelayCoroutine;
        private Dictionary<string, List<AudioClip>> _combatClips;
        private AudioSource[] _combatSources;
        private int _nextCombatSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Instance.AdoptSceneClipsFrom(this);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent != null)
            {
                transform.SetParent(null, true);
            }
            DontDestroyOnLoad(gameObject);

            EnsureClipsLoaded();
            EnsureAudioSources();
        }

        private void AdoptSceneClipsFrom(AudioManager other)
        {
            if (other == null) return;
            if (challengeCombatMusic == null && other.challengeCombatMusic != null) challengeCombatMusic = other.challengeCombatMusic;
            if (combatMusic == null && other.combatMusic != null) combatMusic = other.combatMusic;
            if (worldMapMusic == null && other.worldMapMusic != null) worldMapMusic = other.worldMapMusic;
            if (victorySound == null && other.victorySound != null) victorySound = other.victorySound;
            if (defeatSound == null && other.defeatSound != null) defeatSound = other.defeatSound;
        }

        private void Start()
        {
            EnsureClipsLoaded();
            if (_fadeCoroutine == null &&
                _playlistCoroutine == null &&
                bgmPlaylist != null &&
                bgmPlaylist.Count > 0 &&
                bgmSource != null &&
                !bgmSource.isPlaying)
            {
                StartBGMPlaylist();
            }
        }

        private void EnsureAudioSources()
        {
            if (sfxSource == null)
            {
                GameObject sfxObj = new GameObject("SFX_Source");
                sfxObj.transform.SetParent(transform, false);
                sfxSource = sfxObj.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
            }

            if (bgmSource == null)
            {
                GameObject bgmObj = new GameObject("BGM_Source");
                bgmObj.transform.SetParent(transform, false);
                bgmSource = bgmObj.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = false; // We handle track cycling manually
            }

            if (moveSource == null)
            {
                GameObject moveObj = new GameObject("Move_Source");
                moveObj.transform.SetParent(transform, false);
                moveSource = moveObj.AddComponent<AudioSource>();
                moveSource.playOnAwake = false;
                moveSource.loop = true;
            }

            sfxSource.volume = sfxVolume;
            bgmSource.volume = bgmVolume;
            moveSource.volume = sfxVolume;
        }

        #region SFX Triggers
        public void PlayMeleeSound()
        {
            PlaySFXWithDelay(meleeSound, meleeSoundDelay);
        }

        public void PlayRangedSound()
        {
            PlaySFXWithDelay(rangedSound, rangedSoundDelay);
        }

        public void PlayRetaliationSound()
        {
            PlaySFXWithDelay(retaliationSound, retaliationSoundDelay);
        }

        /// <summary>
        /// Plays a sound of a troop's attack at a pitch, picking one at random if there are several. The files are in
        /// Resources/Audio/Combat, named after the sound, such as FireBreath.wav or BowShot_2.wav.
        /// </summary>
        public void PlayCombatSound(CombatSound sound, float pitch)
        {
            if (_combatSoundTimes.TryGetValue(sound, out float last) && Time.unscaledTime - last < 0.05f) return; // Several targets hit at once are one sound
            AudioClip clip = GetCombatClip(sound);
            if (clip == null) return;
            _combatSoundTimes[sound] = Time.unscaledTime;
            EnsureAudioSources();
            if (_combatSources == null)
            {
                // Pitch belongs to the source, so sounds that overlap need one each
                _combatSources = new AudioSource[8];
                for (int i = 0; i < _combatSources.Length; i++)
                {
                    var sourceObj = new GameObject("Combat_Source" + i);
                    sourceObj.transform.SetParent(transform, false);
                    _combatSources[i] = sourceObj.AddComponent<AudioSource>();
                    _combatSources[i].playOnAwake = false;
                }
            }
            AudioSource source = _combatSources[_nextCombatSource];
            _nextCombatSource = (_nextCombatSource + 1) % _combatSources.Length;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = sfxVolume;
            source.Play();
        }

        private readonly Dictionary<CombatSound, float> _combatSoundTimes = new Dictionary<CombatSound, float>();

        private AudioClip GetCombatClip(CombatSound sound)
        {
            if (_combatClips == null)
            {
                _combatClips = new Dictionary<string, List<AudioClip>>();
                foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Audio/Combat"))
                {
                    string key = clip.name.Split('_')[0];
                    if (!_combatClips.TryGetValue(key, out List<AudioClip> clips)) _combatClips[key] = clips = new List<AudioClip>();
                    clips.Add(clip);
                }
            }
            if (_combatClips.TryGetValue(sound.ToString(), out List<AudioClip> choices)) return choices[Random.Range(0, choices.Count)];
            if (sound >= CombatSound.HitFlesh) return null;
            return sound switch
            {
                CombatSound.BowShot => rangedSound,
                CombatSound.SpearThrow => rangedSound,
                CombatSound.CrossbowShot => rangedSound,
                CombatSound.TubeShot => rangedSound,
                CombatSound.MagicShot => rangedSound,
                CombatSound.MagicHit => null,
                CombatSound.BowDraw => null,
                CombatSound.ArrowHit => null,
                _ => meleeSound
            };
        }

        public void PlayMoveSound()
        {
            if (moveSound == null) return;
            EnsureAudioSources();

            if (moveSoundDelay <= 0f)
            {
                StartMoveAudioInternal();
            }
            else
            {
                if (_moveDelayCoroutine != null) StopCoroutine(_moveDelayCoroutine);
                _moveDelayCoroutine = StartCoroutine(PlayMoveSoundDelayedCoroutine());
            }
        }

        private IEnumerator PlayMoveSoundDelayedCoroutine()
        {
            yield return new WaitForSeconds(moveSoundDelay);
            StartMoveAudioInternal();
        }

        private void StartMoveAudioInternal()
        {
            if (moveSound == null || moveSource == null) return;
            moveSource.clip = moveSound;
            moveSource.loop = true;
            moveSource.volume = sfxVolume;

            if (!moveSource.isPlaying)
            {
                moveSource.Play();
            }
        }

        public void StopMoveSound()
        {
            if (_moveDelayCoroutine != null)
            {
                StopCoroutine(_moveDelayCoroutine);
                _moveDelayCoroutine = null;
            }

            if (moveSource != null && moveSource.isPlaying)
            {
                moveSource.Stop();
            }
        }

        public void PlayHitSound()
        {
            PlaySFXWithDelay(hitSound, hitSoundDelay);
        }

        public void PlayDeathSound()
        {
            PlaySFXWithDelay(deathSound, deathSoundDelay);
        }

        public void PlayButtonClickSound()
        {
            PlaySFXWithDelay(buttonClickSound, buttonClickSoundDelay);
        }

        public void StopMusic()
        {
            if (_playlistCoroutine != null)
            {
                StopCoroutine(_playlistCoroutine);
                _playlistCoroutine = null;
            }
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
            if (bgmSource != null) bgmSource.Stop();
        }

        public void StopSFX()
        {
            if (sfxSource != null) sfxSource.Stop();
            if (_combatSources != null) System.Array.ForEach(_combatSources, source => source.Stop());
            StopMoveSound();
        }

        public void PlayVictorySound()
        {
            StopMusic();
            PlaySFXWithDelay(victorySound, 0f);
        }

        public void PlayDefeatSound()
        {
            StopMusic();
            PlaySFXWithDelay(defeatSound, 0f);
        }

        public void PlayNotificationSound(AudioClip customClip = null)
        {
            AudioClip clip = customClip != null ? customClip : pickupNotificationSound;
            if (clip != null) PlaySFXWithDelay(clip, 0f);
        }

        public void PlaySFXWithDelay(AudioClip clip, float delay, float volumeScale = 1.0f)
        {
            if (clip == null) return;
            if (delay <= 0f)
            {
                PlaySFX(clip, volumeScale);
            }
            else
            {
                StartCoroutine(PlaySFXDelayedCoroutine(clip, delay, volumeScale));
            }
        }

        private IEnumerator PlaySFXDelayedCoroutine(AudioClip clip, float delay, float volumeScale)
        {
            yield return new WaitForSeconds(delay);
            PlaySFX(clip, volumeScale);
        }

        public void PlaySFX(AudioClip clip, float volumeScale = 1.0f)
        {
            if (clip == null) return;
            EnsureAudioSources();
            sfxSource.PlayOneShot(clip, volumeScale * sfxVolume);
        }
        #endregion

        #region BGM Playlist Management
        public void StartBGMPlaylist()
        {
            EnsureAudioSources();
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
            if (_playlistCoroutine != null)
            {
                StopCoroutine(_playlistCoroutine);
                _playlistCoroutine = null;
            }
            _playlistCoroutine = StartCoroutine(BGMPlaylistCoroutine());
        }

        private IEnumerator BGMPlaylistCoroutine()
        {
            if (bgmPlaylist == null || bgmPlaylist.Count == 0) yield break;

            while (true)
            {
                if (shufflePlaylist)
                {
                    _currentTrackIndex = Random.Range(0, bgmPlaylist.Count);
                }
                else
                {
                    _currentTrackIndex = (_currentTrackIndex + 1) % bgmPlaylist.Count;
                }

                AudioClip currentClip = bgmPlaylist[_currentTrackIndex];
                if (currentClip != null)
                {
                    bgmSource.clip = currentClip;
                    bgmSource.volume = bgmVolume;
                    bgmSource.Play();

                    // Wait while music track is playing
                    while (bgmSource.isPlaying)
                    {
                        if (loopSingleTrack)
                        {
                            bgmSource.loop = true;
                        }
                        else
                        {
                            bgmSource.loop = false;
                        }
                        yield return null;
                    }
                }
                else
                {
                    yield return new WaitForSeconds(1.0f);
                }
            }
        }

        public void NextBGM()
        {
            if (bgmPlaylist.Count == 0) return;
            if (bgmSource != null) bgmSource.Stop();
        }

        public float SFXVolume => sfxVolume;
        public float MusicVolume => bgmVolume;

        public void SetSFXVolume(float vol)
        {
            sfxVolume = Mathf.Clamp01(vol);
            if (sfxSource != null) sfxSource.volume = sfxVolume;
        }

        public void SetMusicVolume(float vol)
        {
            bgmVolume = Mathf.Clamp01(vol);
            if (bgmSource != null) bgmSource.volume = bgmVolume;
        }

        public void PlayWorldMapMusic()
        {
            EnsureClipsLoaded();
            EnsureAudioSources();
            if (worldMapPlaylist != null && worldMapPlaylist.Count > 0)
            {
                AudioClip clip = shufflePlaylist ? worldMapPlaylist[Random.Range(0, worldMapPlaylist.Count)] : worldMapPlaylist[0];
                CrossfadeMusic(clip);
            }
            else if (worldMapMusic != null)
            {
                CrossfadeMusic(worldMapMusic);
            }
            else if (bgmPlaylist != null && bgmPlaylist.Count > 0)
            {
                AudioClip clip = shufflePlaylist ? bgmPlaylist[Random.Range(0, bgmPlaylist.Count)] : bgmPlaylist[0];
                CrossfadeMusic(clip);
            }
            else
            {
                Debug.LogWarning("[AudioManager] PlayWorldMapMusic called, but no music clips assigned in worldMapPlaylist, worldMapMusic, or bgmPlaylist!");
            }
        }

        public void PlayCombatMusic()
        {
            PlayCombatMusic(isChallenge: false);
        }

        public void PlayCombatMusic(bool isChallenge)
        {
            StopSFX();
            EnsureClipsLoaded();
            EnsureAudioSources();

            if (isChallenge && challengeCombatMusic != null)
            {
                CrossfadeMusic(challengeCombatMusic);
                return;
            }

            if (combatPlaylist != null && combatPlaylist.Count > 0)
            {
                AudioClip clip = shufflePlaylist ? combatPlaylist[Random.Range(0, combatPlaylist.Count)] : combatPlaylist[0];
                CrossfadeMusic(clip);
            }
            else if (combatMusic != null)
            {
                CrossfadeMusic(combatMusic);
            }
            else if (bgmPlaylist != null && bgmPlaylist.Count > 0)
            {
                AudioClip clip = shufflePlaylist ? bgmPlaylist[Random.Range(0, bgmPlaylist.Count)] : bgmPlaylist[0];
                CrossfadeMusic(clip);
            }
            else
            {
                Debug.LogWarning("[AudioManager] PlayCombatMusic called, but no music clips assigned in combatPlaylist, combatMusic, or bgmPlaylist!");
            }
        }

        public void PlayMenuMusic()
        {
            StopSFX();
            EnsureClipsLoaded();
            EnsureAudioSources();

            if (bgmPlaylist != null && bgmPlaylist.Count > 0)
            {
                StartBGMPlaylist();
            }
            else if (worldMapMusic != null)
            {
                CrossfadeMusic(worldMapMusic);
            }
            else
            {
                StopMusic();
            }
        }

        public void CrossfadeMusic(AudioClip newClip)
        {
            EnsureAudioSources();
            if (bgmSource == null || newClip == null) return;
            if (bgmSource.clip == newClip && bgmSource.isPlaying) return;

            if (_playlistCoroutine != null)
            {
                StopCoroutine(_playlistCoroutine);
                _playlistCoroutine = null;
            }
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }

            _fadeCoroutine = StartCoroutine(FadeToNewClip(newClip));
        }

        private IEnumerator FadeToNewClip(AudioClip newClip)
        {
            float halfFade = Mathf.Max(0.1f, fadeDuration * 0.5f);

            if (bgmSource.isPlaying && bgmSource.volume > 0.001f)
            {
                float startVolume = bgmSource.volume;
                float timer = 0f;
                while (timer < halfFade)
                {
                    timer += Time.deltaTime;
                    bgmSource.volume = Mathf.Lerp(startVolume, 0f, timer / halfFade);
                    yield return null;
                }
            }

            bgmSource.Stop();
            bgmSource.clip = newClip;
            bgmSource.loop = true;
            bgmSource.volume = 0f;
            bgmSource.Play();

            float fadeInTimer = 0f;
            while (fadeInTimer < halfFade)
            {
                fadeInTimer += Time.deltaTime;
                bgmSource.volume = Mathf.Lerp(0f, bgmVolume, fadeInTimer / halfFade);
                yield return null;
            }

            bgmSource.volume = bgmVolume;
            _fadeCoroutine = null;
        }
        #endregion

        /// <summary>
        /// Helper to ensure an AudioManager instance exists in the current scene.
        /// </summary>
        public void EnsureClipsLoaded()
        {
            if (worldMapMusic == null ||
                (worldMapPlaylist == null || worldMapPlaylist.Count == 0) ||
                combatMusic == null ||
                (combatPlaylist == null || combatPlaylist.Count == 0) ||
                challengeCombatMusic == null ||
                victorySound == null ||
                defeatSound == null)
            {
                var musicClips = Resources.LoadAll<AudioClip>("Audio/Music");
                foreach (var clip in musicClips)
                {
                    if (clip == null) continue;
                    string n = clip.name.ToLowerInvariant();

                    // Check Win/Lose stingers FIRST so filenames like "Haven Lose Battle OST"
                    // or "Haven Win Battle OST" never get added to combatPlaylist!
                    if (n.Contains("win") || n.Contains("victory"))
                    {
                        if (victorySound == null) victorySound = clip;
                    }
                    else if (n.Contains("lose") || n.Contains("defeat"))
                    {
                        if (defeatSound == null) defeatSound = clip;
                    }
                    else if (n.Contains("challenge"))
                    {
                        if (challengeCombatMusic == null) challengeCombatMusic = clip;
                    }
                    else if (n.Contains("preserve") || n.Contains("nature") || n.Contains("world"))
                    {
                        if (worldMapMusic == null) worldMapMusic = clip;
                        if (worldMapPlaylist == null) worldMapPlaylist = new List<AudioClip>();
                        if (!worldMapPlaylist.Contains(clip)) worldMapPlaylist.Add(clip);
                    }
                    else if (n.Contains("battle") || n.Contains("combat") || n.Contains("soundtrack"))
                    {
                        if (combatMusic == null) combatMusic = clip;
                        if (combatPlaylist == null) combatPlaylist = new List<AudioClip>();
                        if (!combatPlaylist.Contains(clip)) combatPlaylist.Add(clip);
                    }
                }
            }

            if (moveSound == null || meleeSound == null || rangedSound == null)
            {
                var sfxClips = Resources.LoadAll<AudioClip>("Audio/SFX");
                foreach (var clip in sfxClips)
                {
                    if (clip == null) continue;
                    string n = clip.name.ToLower();
                    if (n.Contains("walking") || n.Contains("grass") || n.Contains("move") || n.Contains("step"))
                    {
                        moveSound = clip;
                    }
                    else if (n.Contains("sword") || n.Contains("slash") || n.Contains("melee"))
                    {
                        meleeSound = clip;
                    }
                    else if (n.Contains("cut-through") || n.Contains("armor") || n.Contains("clang"))
                    {
                        retaliationSound = clip;
                        if (hitSound == null) hitSound = clip;
                    }
                    else if (n.Contains("crossbow") || n.Contains("bow") || n.Contains("ranged"))
                    {
                        rangedSound = clip;
                    }
                    else if (n.Contains("lock-tap") || n.Contains("button") || n.Contains("click"))
                    {
                        buttonClickSound = clip;
                    }
                }
            }
        }

        public static AudioManager GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<AudioManager>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject prefab = Resources.Load<GameObject>("AudioManager");
                    if (prefab != null)
                    {
                        GameObject instantiated = Instantiate(prefab);
                        instantiated.name = "AudioManager";
                        Instance = instantiated.GetComponent<AudioManager>();
                    }
                    else
                    {
                        GameObject audioObj = new GameObject("AudioManager");
                        Instance = audioObj.AddComponent<AudioManager>();
                    }
                }
            }
            if (Instance != null)
            {
                Instance.EnsureClipsLoaded();
            }
            return Instance;
        }
    }
}
