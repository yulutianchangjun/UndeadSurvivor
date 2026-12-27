using UnityEngine;
using UndeadSurvivor.Audio;

namespace UndeadSurvivor.Combat
{
    /// <summary>枪械的开火方式（由 FireStrategyFactory 映射到具体策略实现）。</summary>
    public enum FirePattern
    {
        /// <summary>单发：每次触发发射 1 枚弹丸。</summary>
        Single,

        /// <summary>散射：每次触发同时发射多枚带扩散角的弹丸（霰弹枪）。</summary>
        Spread,

        /// <summary>点射：每次触发按间隔连续发射若干枚弹丸（三连发）。</summary>
        Burst
    }

    /// <summary>
    /// 枪械只读配置（ScriptableObject）。
    /// 为什么用 SO：所有枪械共享同一份数据结构，新增枪械只需新建资产；
    /// 运行时弹药/冷却等可变状态放在 WeaponInstance，绝不写回本资产（避免污染共享配置）。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Weapons/Weapon Definition", fileName = "Weapon_New")]
    public class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string id = "weapon_new";
        [SerializeField] private string displayName = "New Weapon";
        [SerializeField] private Sprite icon;
        [TextArea, SerializeField] private string description = "";

        [Header("Combat")]
        [SerializeField, Min(0f)] private float baseDamage = 10f;
        [SerializeField, Min(0.01f)] private float fireInterval = 0.25f;
        [SerializeField, Min(1)] private int magazineSize = 12;
        [SerializeField, Min(0f)] private float reloadTime = 1.5f;
        [SerializeField, Min(0.1f)] private float range = 12f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 16f;
        [SerializeField, Min(0)] private int pierceCount = 0;

        [Header("Fire Pattern")]
        [SerializeField] private FirePattern firePattern = FirePattern.Single;

        [Tooltip("仅 Spread 使用：每次发射的弹丸数量。")]
        [SerializeField, Min(1)] private int projectilesPerShot = 1;

        [Tooltip("仅 Spread 使用：全部弹丸覆盖的总角度（度）。")]
        [SerializeField, Min(0f)] private float spreadAngle = 0f;

        [Tooltip("仅 Burst 使用：一次触发连续发射的弹丸数量。")]
        [SerializeField, Min(1)] private int burstCount = 3;

        [Tooltip("仅 Burst 使用：连续发射之间的间隔（秒）。")]
        [SerializeField, Min(0.01f)] private float burstInterval = 0.06f;

        [Header("Ammo")]
        [SerializeField, Min(0)] private int startingReserveAmmo = 60;
        [SerializeField, Min(1)] private int maxReserveAmmo = 120;

        [Header("Projectile")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(0.01f)] private float projectileHitRadius = 0.12f;

        [Header("Audio")]
        [Tooltip("开火音效（由 GameSfxListener 读取并交给 AudioManager 播放；SfxId.None 表示静音）。")]
        [SerializeField] private SfxId fireSfx = SfxId.PistolShot;

        /// <summary>唯一 ID（商店、存档、掉落引用用）。</summary>
        public string Id => id;

        /// <summary>显示名称。</summary>
        public string DisplayName => displayName;

        /// <summary>图标（UI 用）。</summary>
        public Sprite Icon => icon;

        /// <summary>描述文本。</summary>
        public string Description => description;

        /// <summary>基础单发伤害（未计玩家属性增幅）。</summary>
        public float BaseDamage => baseDamage;

        /// <summary>两次开火之间的最小间隔（秒）。</summary>
        public float FireInterval => fireInterval;

        /// <summary>弹匣容量。</summary>
        public int MagazineSize => magazineSize;

        /// <summary>换弹时长（秒）。</summary>
        public float ReloadTime => reloadTime;

        /// <summary>子弹最大飞行距离（单位）。</summary>
        public float Range => range;

        /// <summary>子弹飞行速度（单位/秒）。</summary>
        public float ProjectileSpeed => projectileSpeed;

        /// <summary>可额外穿透的目标数量（0 表示命中即消失）。</summary>
        public int PierceCount => pierceCount;

        /// <summary>开火方式。</summary>
        public FirePattern FirePattern => firePattern;

        /// <summary>散射弹丸数量。</summary>
        public int ProjectilesPerShot => projectilesPerShot;

        /// <summary>散射总角度（度）。</summary>
        public float SpreadAngle => spreadAngle;

        /// <summary>点射发数。</summary>
        public int BurstCount => burstCount;

        /// <summary>点射间隔（秒）。</summary>
        public float BurstInterval => burstInterval;

        /// <summary>初始备用弹药。</summary>
        public int StartingReserveAmmo => startingReserveAmmo;

        /// <summary>备用弹药上限。</summary>
        public int MaxReserveAmmo => maxReserveAmmo;

        /// <summary>弹丸预制体（必须带 Projectile 组件）。</summary>
        public GameObject ProjectilePrefab => projectilePrefab;

        /// <summary>弹丸命中检测半径。</summary>
        public float ProjectileHitRadius => projectileHitRadius;

        /// <summary>开火音效标识（数据驱动：新增枪械可在 Inspector 选择自己的开火音色）。</summary>
        public SfxId FireSfx => fireSfx;
    }
}
