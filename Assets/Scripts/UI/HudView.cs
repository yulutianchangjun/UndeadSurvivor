using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 游戏内 HUD 视图：生命/经验条与文本、金币、波次与剩余敌人数、当前武器弹药、休整期商店入口。
    /// 设计要点：
    /// - 只读数据与发意图：不直接修改血量/金币/波次，只在点击商店按钮时调用 GameManager.RequestState；
    /// - 生命/经验/金币通过各自组件的事件更新；波次三计数器与武器实时状态（换弹进度、弹匣增幅）变化无事件，用缓存变化检测轻量轮询；
    /// - 所有文本仅在数值变化时重写，避免每帧产生字符串 GC；
    /// - 使用 unscaled 时间无关（HUD 不需要自己计时，倒计时读 WaveManager 的缩放时间值，暂停时冻结显示）。
    /// </summary>
    [DisallowMultipleComponent]
    public class HudView : MonoBehaviour
    {
        [Header("Data Sources")]
        [SerializeField] private CharacterHealth health;
        [SerializeField] private ExperienceManager experience;
        [SerializeField] private Wallet wallet;
        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private GameManager gameManager;

        [Header("Widgets")]
        [SerializeField] private UIFillBar healthBar;
        [SerializeField] private Text healthText;
        [SerializeField] private UIFillBar experienceBar;
        [SerializeField] private Text experienceText;
        [SerializeField] private Text coinsText;
        [SerializeField] private Text waveText;
        [SerializeField] private Text weaponText;
        [SerializeField] private Button shopButton;

        // 变化检测缓存：只有值变化才更新 UI 文本
        private int _lastHealth = -1;
        private int _lastMaxHealth = -1;
        private int _lastLevel = -1;
        private int _lastExperience = -1;
        private int _lastExperienceNext = -1;
        private int _lastCoins = -1;

        private int _lastWave = -2;
        private int _lastRemaining = -1;
        private int _lastRestTenths = -1;
        private WavePhase _lastPhase = WavePhase.Waiting;

        private WeaponInstance _lastWeapon;
        private int _lastMagazine = -1;
        private int _lastCapacity = -1;
        private int _lastReserve = -1;
        private int _lastWeaponIndex = -1;
        private int _lastWeaponCount = -1;
        private bool _lastReloading;
        private bool _lastHadWeapon;
        private string _modePrefix = string.Empty;

        private void Awake()
        {
            if (shopButton != null)
            {
                shopButton.onClick.AddListener(HandleShopClicked);
            }
        }

        private void OnDestroy()
        {
            if (shopButton != null)
            {
                shopButton.onClick.RemoveListener(HandleShopClicked);
            }
        }

        private void OnEnable()
        {
            if (health != null) health.OnHealthChanged += HandleHealthChanged;
            if (experience != null) experience.OnProgressChanged += HandleProgressChanged;
            if (wallet != null) wallet.OnCurrencyChanged += HandleCoinsChanged;
        }

        private void OnDisable()
        {
            if (health != null) health.OnHealthChanged -= HandleHealthChanged;
            if (experience != null) experience.OnProgressChanged -= HandleProgressChanged;
            if (wallet != null) wallet.OnCurrencyChanged -= HandleCoinsChanged;
        }

        private void Start()
        {
            // 模式在进入场景时就已固定（GameManager.Awake 从 GameSession 读取）
            _modePrefix = gameManager != null
                ? (gameManager.IsEndlessMode ? "【无尽】" : "【普通】")
                : string.Empty;

            // 在全部 Awake 完成后再做一次初始刷新（场景加载首帧不会漏掉初始值）
            if (health != null)
            {
                RefreshHealth(health.CurrentHealth, health.MaxHealth);
            }

            if (experience != null)
            {
                RefreshExperience(experience.CurrentExperience, experience.ExperienceToNextLevel, experience.Level);
            }

            if (wallet != null)
            {
                RefreshCoins(wallet.Coins);
            }

            UpdateWave(force: true);
            UpdateWeapon(force: true);
        }

        private void Update()
        {
            UpdateWave(force: false);
            UpdateWeapon(force: false);
        }

        /// <summary>控制休整期「打开商店」按钮显隐（由 UIManager 按 GameState 调用）。</summary>
        public void SetShopButtonVisible(bool visible)
        {
            if (shopButton != null && shopButton.gameObject.activeSelf != visible)
            {
                shopButton.gameObject.SetActive(visible);
            }
        }

        private void HandleShopClicked()
        {
            if (gameManager != null && gameManager.CurrentState == GameState.Resting)
            {
                AudioManager.PlaySfx(SfxId.UiClick);
                gameManager.RequestState(GameState.Shopping);
            }
        }

        // ------------------------------------------------------------------
        // 事件驱动的数值
        // ------------------------------------------------------------------

        private void HandleHealthChanged(int current, int max)
        {
            RefreshHealth(current, max);
        }

        private void RefreshHealth(int current, int max)
        {
            if (current == _lastHealth && max == _lastMaxHealth)
            {
                return;
            }

            _lastHealth = current;
            _lastMaxHealth = max;

            if (healthBar != null) healthBar.SetProgress(current, max);
            if (healthText != null) healthText.text = $"生命 {current}/{max}";
        }

        private void HandleProgressChanged(int currentExp, int requiredExp, int level)
        {
            RefreshExperience(currentExp, requiredExp, level);
        }

        private void RefreshExperience(int currentExp, int requiredExp, int level)
        {
            if (currentExp == _lastExperience && requiredExp == _lastExperienceNext && level == _lastLevel)
            {
                return;
            }

            _lastExperience = currentExp;
            _lastExperienceNext = requiredExp;
            _lastLevel = level;

            if (experienceBar != null) experienceBar.SetProgress(currentExp, requiredExp);
            if (experienceText != null) experienceText.text = $"Lv {level}   经验 {currentExp}/{requiredExp}";
        }

        private void HandleCoinsChanged(int coins)
        {
            RefreshCoins(coins);
        }

        private void RefreshCoins(int coins)
        {
            if (coins == _lastCoins)
            {
                return;
            }

            _lastCoins = coins;
            if (coinsText != null) coinsText.text = $"金币: {coins}";
        }

        // ------------------------------------------------------------------
        // 缓存检测轮询
        // ------------------------------------------------------------------

        private void UpdateWave(bool force)
        {
            if (waveManager == null || waveText == null)
            {
                return;
            }

            int wave = waveManager.CurrentWave;
            WavePhase phase = waveManager.Phase;
            int remaining = waveManager.RemainingEnemies;
            int restTenths = phase == WavePhase.Resting ? Mathf.CeilToInt(waveManager.RestTimeRemaining * 10f) : 0;

            if (!force && wave == _lastWave && remaining == _lastRemaining && restTenths == _lastRestTenths && phase == _lastPhase)
            {
                return;
            }

            _lastWave = wave;
            _lastPhase = phase;
            _lastRemaining = remaining;
            _lastRestTenths = restTenths;

            if (wave <= 0)
            {
                waveText.text = $"{_modePrefix}准备迎战…";
                return;
            }

            if (phase == WavePhase.Resting)
            {
                waveText.text = $"{_modePrefix}第 {wave} 波完成  ·  休整 {waveManager.RestTimeRemaining:0.0}s 后进入第 {wave + 1} 波";
                return;
            }

            string waveLabel = _modePrefix + $"第 {wave} 波";
            if (!string.IsNullOrEmpty(_modePrefix) && _modePrefix == "【普通】" && waveManager.FinalWave > 0)
            {
                waveLabel += $"  ({wave}/{waveManager.FinalWave})";
            }

            waveText.text = $"{waveLabel}  ·  剩余敌人 {remaining}  ·  {PhaseLabel(phase)}";
        }

        private void UpdateWeapon(bool force)
        {
            if (weaponInventory == null || weaponText == null)
            {
                return;
            }

            WeaponInstance weapon = weaponInventory.ActiveWeapon;
            if (weapon == null)
            {
                if (force || _lastHadWeapon)
                {
                    _lastHadWeapon = false;
                    _lastWeapon = null;
                    weaponText.text = "未装备武器";
                }

                return;
            }

            int magazine = weapon.AmmoInMagazine;
            int capacity = weapon.MagazineCapacity;
            int reserve = weapon.ReserveAmmo;
            bool reloading = weapon.IsReloading;
            int index = weaponInventory.ActiveIndex + 1;
            int count = weaponInventory.Weapons.Count;

            if (!force
                && ReferenceEquals(weapon, _lastWeapon)
                && magazine == _lastMagazine
                && capacity == _lastCapacity
                && reserve == _lastReserve
                && reloading == _lastReloading
                && index == _lastWeaponIndex
                && count == _lastWeaponCount
                && _lastHadWeapon)
            {
                return;
            }

            _lastWeapon = weapon;
            _lastMagazine = magazine;
            _lastCapacity = capacity;
            _lastReserve = reserve;
            _lastReloading = reloading;
            _lastWeaponIndex = index;
            _lastWeaponCount = count;
            _lastHadWeapon = true;

            string reloadSuffix = reloading ? "   [换弹中…]" : string.Empty;
            weaponText.text = $"{weapon.Definition.DisplayName}  ({index}/{count})\n弹匣 {magazine}/{capacity}   备弹 {reserve}{reloadSuffix}";
        }

        private static string PhaseLabel(WavePhase phase)
        {
            switch (phase)
            {
                case WavePhase.Waiting:
                    return "准备中";
                case WavePhase.Spawning:
                    return "敌袭中";
                case WavePhase.Fighting:
                    return "战斗中";
                case WavePhase.Resting:
                    return "休整中";
                default:
                    return string.Empty;
            }
        }
    }
}
