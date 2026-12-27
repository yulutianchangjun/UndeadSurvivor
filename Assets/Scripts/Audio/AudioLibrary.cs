using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Audio
{
    /// <summary>
    /// 音效库（ScriptableObject）：把 SfxId 映射到 AudioClip 与条目音量。
    /// 为什么单独做数据表：逻辑代码只认 SfxId，不引用具体 AudioClip 路径；
    /// 替换占位音效、微调单个音效音量都只改这张表（Stage9Setup 可自动填充）。
    /// 注意：每个 ScriptableObject 类必须放在同名文件中，否则资产 m_Script 会丢失。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Audio/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        /// <summary>单条映射：音效标识 → 片段 + 音量。</summary>
        [Serializable]
        public class SfxEntry
        {
            [SerializeField] private SfxId id;
            [SerializeField] private AudioClip clip;
            [SerializeField, Range(0f, 1f)] private float volume = 1f;

            public SfxId Id => id;
            public AudioClip Clip => clip;
            public float Volume => volume;

            public SfxEntry() { }

            public SfxEntry(SfxId id, AudioClip clip, float volume)
            {
                this.id = id;
                this.clip = clip;
                this.volume = volume;
            }
        }

        [SerializeField] private List<SfxEntry> entries = new List<SfxEntry>();

        /// <summary>全部映射条目（只读）。</summary>
        public IReadOnlyList<SfxEntry> Entries => entries;

        /// <summary>
        /// 查询指定音效的片段与音量。条目数量很少（约 20 条），直接线性查找即可，避免维护额外字典缓存。
        /// </summary>
        /// <returns>配置了片段时返回 true；未配置或片段为空时返回 false。</returns>
        public bool TryGet(SfxId id, out AudioClip clip, out float volume)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                SfxEntry entry = entries[i];
                if (entry != null && entry.Id == id && entry.Clip != null)
                {
                    clip = entry.Clip;
                    volume = entry.Volume;
                    return true;
                }
            }

            clip = null;
            volume = 0f;
            return false;
        }
    }
}
