using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 사운드 골격. 클립이 아직 없으므로 인터페이스만 만들어 둔다.
    /// null 체크가 전부 들어간 이유 — 클립이 비어 있어도 예외 없이 넘어가야 한다.
    /// 프로토타입 진행을 오디오가 막으면 안 된다.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Sources")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Clips (비어 있어도 무방)")]
        [SerializeField] private AudioClip menuBgm;
        [SerializeField] private AudioClip battleBgm;

        [Header("볼륨 (0~1)")]
        [Tooltip("전체 볼륨. BGM · SFX 각각의 값에 곱해진다.")]
        [Range(0f, 1f)][SerializeField] private float masterVolume = 1f;
        [Range(0f, 1f)][SerializeField] private float bgmVolume = 1f;
        [Range(0f, 1f)][SerializeField] private float sfxVolume = 1f;

        [Header("타격음")]
        [Tooltip("적중할 때마다 이 중 하나가 무작위로 난다. 직전에 난 것은 다시 고르지 않는다.")]
        [SerializeField] private AudioClip[] hitSfx;
        [Tooltip("재생마다 음정을 흔든다. 같은 파일이라도 연타가 기계음처럼 들리지 않는다.")]
        [SerializeField] private Vector2 hitPitchRange = new Vector2(0.94f, 1.06f);
        [Tooltip("장판처럼 여러 명이 한 프레임에 맞아도 이 간격 안에서는 한 번만 난다.")]
        [SerializeField] private float hitSfxInterval = 0.04f;

        /// <summary>직전에 고른 인덱스. 연속 중복을 피하는 데만 쓴다.</summary>
        private int lastHitIndex = -1;
        private float lastHitTime = float.NegativeInfinity;

        /// <summary>상호작용 효과음 전용. 타격음이 sfxSource의 음정을 매번 바꿔서 같이 쓰면 소리가 흔들린다.</summary>
        private AudioSource interactSource;
        private SfxLibrary library;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            if (bgmSource != null) bgmSource.loop = true;

            interactSource = gameObject.AddComponent<AudioSource>();
            interactSource.playOnAwake = false;

            library = Resources.Load<SfxLibrary>(SfxLibrary.ResourcePath);
            if (library == null)
                Debug.LogWarning($"[Audio] Resources/{SfxLibrary.ResourcePath} 가 없다 — 상호작용 효과음이 안 난다.");

            ApplyVolumes();
        }

        // ── 볼륨 ─────────────────────────────────────────

        /// <summary>0~1. 슬라이더(<see cref="PauseMenu"/>)가 현재 값을 읽어 자기 위치를 맞춘다.</summary>
        public float MasterVolume => masterVolume;
        public float BgmVolume => bgmVolume;
        public float SfxVolume => sfxVolume;

        public void SetMasterVolume(float value) { masterVolume = Mathf.Clamp01(value); ApplyVolumes(); }
        public void SetBgmVolume(float value)    { bgmVolume    = Mathf.Clamp01(value); ApplyVolumes(); }
        public void SetSfxVolume(float value)    { sfxVolume    = Mathf.Clamp01(value); ApplyVolumes(); }

        /// <summary>
        /// 저장된 값을 실제 <see cref="AudioSource"/>에 민다.
        /// 마스터를 각 채널에 곱한다 — 마스터만 내려도 둘 다 같이 줄어야 한다.
        ///
        /// 소스가 비어 있어도 조용히 넘어간다. 클립처럼 배선이 덜 된 상태에서도
        /// 프로토타입이 멈추면 안 된다(이 클래스의 기존 규약).
        /// </summary>
        private void ApplyVolumes()
        {
            if (bgmSource != null) bgmSource.volume = masterVolume * bgmVolume;
            if (sfxSource != null) sfxSource.volume = masterVolume * sfxVolume;
            if (interactSource != null) interactSource.volume = masterVolume * sfxVolume;
        }

        /// <summary>
        /// Combat 의 static 이벤트를 문다. 시전자를 모르는 관전자 자리라 여기가 맞다 —
        /// 스킬 · 투사체 · 장판 어느 경로로 맞든 Combat.Attack 한 곳을 지나간다.
        /// </summary>
        private void OnEnable()
        {
            CombatEvents.OnAnyHitLanded += HandleAnyHitLanded;
            BreakableProp.Struck += HandlePropStruck;
            BreakableProp.Broken += HandlePropBroken;
        }

        private void OnDisable()
        {
            CombatEvents.OnAnyHitLanded -= HandleAnyHitLanded;
            BreakableProp.Struck -= HandlePropStruck;
            BreakableProp.Broken -= HandlePropBroken;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void PlayMenuBgm()   => PlayBgm(menuBgm);
        public void PlayBattleBgm() => PlayBgm(battleBgm);

        public void PlayBgm(AudioClip clip)
        {
            if (bgmSource == null || clip == null) return;                 // 클립 없으면 조용히 무시
            if (bgmSource.clip == clip && bgmSource.isPlaying) return;     // 같은 곡 재시작 방지

            bgmSource.clip = clip;
            bgmSource.Play();
        }

        public void StopBgm()
        {
            if (bgmSource != null) bgmSource.Stop();
        }

        public void PlaySfx(AudioClip clip)
        {
            if (sfxSource == null || clip == null) return;

            sfxSource.PlayOneShot(clip);
        }

        // ── 상호작용 효과음 ──────────────────────────────

        /// <summary>
        /// 상황에 맞는 효과음 하나(<see cref="SfxLibrary"/>). 부트를 안 거친 씬이거나 클립이 비어 있으면 조용히 넘어간다.
        /// </summary>
        public static void Play(SfxId id)
        {
            if (Instance != null) Instance.PlayEntry(id);
        }

        private void PlayEntry(SfxId id)
        {
            SfxEntry entry = library != null ? library.Find(id) : null;
            if (entry == null || entry.clips.Length == 0) return;

            AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
            if (clip == null) return;

            interactSource.pitch = Random.Range(entry.pitch.x, entry.pitch.y);
            interactSource.PlayOneShot(clip, entry.volume);
        }

        // ── 파괴물 ───────────────────────────────────────
        // 파괴물은 Combat이 아니라 적중 알림(OnAnyHitLanded)을 안 울린다. 따로 듣는다.

        private float lastPropTime = float.NegativeInfinity;

        private void HandlePropStruck(BreakableProp prop)
        {
            // 광역기가 한 프레임에 여러 개를 때려도 한 번만 난다. 타격음과 같은 이유다.
            if (Time.unscaledTime - lastPropTime < hitSfxInterval) return;
            lastPropTime = Time.unscaledTime;
            PlayEntry(SfxId.PropHit);
        }

        private void HandlePropBroken(BreakableProp prop) => PlayEntry(SfxId.PropBreak);

        // ── 타격음 ───────────────────────────────────────

        private void HandleAnyHitLanded(Combat attacker, Combat victim) => PlayHitSfx();

        /// <summary>적중 한 번. 클립이 비어 있으면 조용히 넘어간다.</summary>
        public void PlayHitSfx()
        {
            if (sfxSource == null || hitSfx == null || hitSfx.Length == 0) return;

            // 다단 히트와 장판은 한 프레임에 수십 번 들어온다. 그대로 겹치면 위상이 쌓여
            // 소리가 찢어지므로 최소 간격을 둔다. 시간 정지 연출 중에도 나야 해서 unscaled.
            if (Time.unscaledTime - lastHitTime < hitSfxInterval) return;

            AudioClip clip = PickHitClip();
            if (clip == null) return;

            lastHitTime = Time.unscaledTime;
            sfxSource.pitch = Random.Range(hitPitchRange.x, hitPitchRange.y);
            sfxSource.PlayOneShot(clip);
        }

        /// <summary>
        /// 직전 것을 뺀 나머지에서 균등하게 뽑는다.
        /// 뽑고 나서 다시 굴리는 방식은 최악의 경우 무한 루프라 인덱스를 밀어 처리한다.
        /// </summary>
        private AudioClip PickHitClip()
        {
            int count = hitSfx.Length;

            int index;
            if (count == 1 || lastHitIndex < 0)
            {
                index = Random.Range(0, count);
            }
            else
            {
                index = Random.Range(0, count - 1);
                if (index >= lastHitIndex) index++;
            }

            lastHitIndex = index;
            return hitSfx[index];
        }
    }
}
