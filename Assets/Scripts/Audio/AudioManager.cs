using System;
using UnityEngine;

namespace UndeadSurvivor.Audio
{
    /// <summary>
    /// 音频播放服务（场景级，每个场景一个）：持有若干复用的 2D AudioSource，按 SfxId 播放一次性音效。
    /// 设计要点：
    /// - 只负责「怎么播放」：音量（条目音量 × 主音量）、轻微音高抖动、音源轮询；不认识任何玩法系统；
    /// - 「什么时候播放」由 GameSfxListener 订阅游戏事件后调用，避免玩法代码到处引用 AudioManager；
    /// - AudioSource 播放不受 Time.timeScale 影响，因此暂停/升级/商店界面期间的按钮与提示音仍能正常发声；
    /// - 静态 PlaySfx 在场景没有 AudioManager 时安全空操作（测试/工具场景不崩溃）。
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        [Header("Library")]
        [SerializeField] private AudioLibrary library;

        [Header("Playback")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;
        [Tooltip("同时可叠加播放的音效数量（轮询复用最空闲的 AudioSource）。")]
        [SerializeField, Range(1, 24)] private int sourceCount = 12;
        [Tooltip("每次播放的随机音高抖动比例（±），避免连续射击/连续拾取听起来呆板。")]
        [SerializeField, Range(0f, 0.3f)] private float pitchJitter = 0.04f;

        /// <summary>当前场景的音频服务（没有时为 null，静态 PlaySfx 会安全忽略）。</summary>
        public static AudioManager Instance { get; private set; }

        /// <summary>音效库（测试/查询用）。</summary>
        public AudioLibrary Library => library;

        /// <summary>累计成功播放次数（测试/调试用）。</summary>
        public int PlayedCount { get; private set; }

        /// <summary>最近一次成功播放的音效标识（测试/调试用）。</summary>
        public SfxId LastPlayedSfx { get; private set; }

        /// <summary>临时静音开关（不改变库配置）。</summary>
        public bool IsMuted { get; set; }

        private AudioSource[] _sources;
        private int _nextSource;
        private System.Random _random;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // 场景里已有音频服务（例如编辑器中残留场景）：停用自己，不销毁对象上的其它组件
                Debug.LogWarning($"[AudioManager] 场景中已存在 AudioManager，已停用重复实例 {name}。");
                enabled = false;
                return;
            }

            Instance = this;
            _random = new System.Random();
            BuildSources();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void BuildSources()
        {
            int count = Mathf.Max(1, sourceCount);
            _sources = new AudioSource[count];
            for (int i = 0; i < count; i++)
            {
                var sourceGo = new GameObject($"SfxSource_{i}");
                sourceGo.transform.SetParent(transform, false);
                var source = sourceGo.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f; // 2D 音效：不随距离衰减
                source.volume = 1f;
                _sources[i] = source;
            }
        }

        /// <summary>
        /// 播放一个音效。
        /// </summary>
        /// <returns>仍有可播放内容且已触发播放时返回 true；流为空、静音、未配置或无音源时返回 false。</returns>
        public bool Play(SfxId id)
        {
            if (id == SfxId.None || IsMuted || library == null || _sources == null || _sources.Length == 0)
            {
                return false;
            }

            if (!library.TryGet(id, out AudioClip clip, out float entryVolume) || clip == null)
            {
                return false;
            }

            AudioSource source = NextSource();
            if (source == null)
            {
                return false;
            }

            // 轻微随机音高：连续开火/连续拾取不会完全同质
            float jitter = ((float)_random.NextDouble() * 2f - 1f) * pitchJitter;
            source.pitch = Mathf.Max(0.5f, 1f + jitter);
            source.PlayOneShot(clip, Mathf.Clamp01(entryVolume * masterVolume));

            PlayedCount++;
            LastPlayedSfx = id;
            return true;
        }

        /// <summary>静态快捷入口：场景没有 AudioManager 时静默忽略（测试与工具场景安全）。</summary>
        public static void PlaySfx(SfxId id)
        {
            if (Instance != null)
            {
                Instance.Play(id);
            }
        }

        /// <summary>优先选择空闲音源；全部在播时按轮询覆盖最旧的一个（PlayOneShot 仍会叠加播完旧片段）。</summary>
        private AudioSource NextSource()
        {
            int count = _sources.Length;
            for (int i = 0; i < count; i++)
            {
                int index = (_nextSource + i) % count;
                if (!_sources[index].isPlaying)
                {
                    _nextSource = (index + 1) % count;
                    return _sources[index];
                }
            }

            AudioSource fallback = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % count;
            return fallback;
        }
    }
}
