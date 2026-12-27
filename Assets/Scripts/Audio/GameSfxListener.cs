using System;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Spawning;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Audio
{
    /// <summary>
    /// 游戏音效监听器（表现层适配器）：订阅玩法事件 → 映射为 SfxId → 调用 AudioManager.PlaySfx。
    /// 为什么单独一层而不让各系统直接播音效：
    /// - 玩法系统只负责「广播发生了什么」（组件事件 / GameEvents），不依赖 Audio 命名空间；
    /// - 音效映射集中在一处（表格式 switch），改触发时机、换音效、临时屏蔽都只改这一个文件；
    /// - 全部订阅在 OnEnable 建立、OnDisable 对称解除（含静态 GameEvents），场景卸载不残留委托。
    /// 敌人受击没有场景级事件：通过 SpawnManager.OnEnemySpawned 为每个实例订阅 EnemyHealth.OnEnemyDamaged，
    /// 死亡（GameEvents.EnemyDied）时解除，池化复用再次生成时重新订阅（先 - 后 + 避免重复）。
    /// </summary>
    [DisallowMultipleComponent]
    public class GameSfxListener : MonoBehaviour
    {
        [Header("Player")]
        [SerializeField] private CharacterHealth playerHealth;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private MeleeController meleeController;
        [SerializeField] private PlayerDash playerDash;
        [SerializeField] private PlayerPickupCollector pickupCollector;
        [SerializeField] private ExperienceManager experienceManager;
        [SerializeField] private GameManager gameManager;

        [Header("Managers")]
        [SerializeField] private SpawnManager spawnManager;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private TreasureManager treasureManager;

        [Header("Throttle")]
        [Tooltip("敌人受击音效的最小间隔（秒，真实时间），避免霰弹枪一枪多枚弹丸同时命中时叠加过响。")]
        [SerializeField, Min(0f)] private float hitSoundMinInterval = 0.035f;

        private float _lastHitSoundTime = -10f;

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDamaged += HandlePlayerDamaged;
                playerHealth.OnDied += HandlePlayerDied;
            }

            if (weaponController != null)
            {
                weaponController.OnFired += HandleWeaponFired;
                weaponController.OnReloadStarted += HandleReloadStarted;
                weaponController.OnDryFire += HandleDryFire;
            }

            if (meleeController != null)
            {
                meleeController.OnMeleePerformed += HandleMeleePerformed;
            }

            if (playerDash != null)
            {
                playerDash.OnDashStarted += HandleDashStarted;
            }

            if (gameManager != null)
            {
                gameManager.OnGameStateChanged += HandleGameStateChanged;
            }

            if (pickupCollector != null)
            {
                pickupCollector.OnPickupCollected += HandlePickupCollected;
            }

            if (experienceManager != null)
            {
                experienceManager.OnLevelUp += HandleLevelUp;
            }

            if (spawnManager != null)
            {
                spawnManager.OnEnemySpawned += HandleEnemySpawned;
            }

            if (waveManager != null)
            {
                waveManager.OnWaveStarted += HandleWaveStarted;
                waveManager.OnWaveCompleted += HandleWaveCompleted;
            }

            if (shopManager != null)
            {
                shopManager.OnPurchaseCompleted += HandlePurchaseCompleted;
            }

            if (treasureManager != null)
            {
                treasureManager.OnRewardOffered += HandleRewardOffered;
            }

            // 静态全局事件：宝箱掉落与敌人死亡（死亡同时用于解除该实例的受击订阅）
            GameEvents.EnemyDied += HandleEnemyDied;
            GameEvents.TreasureRequested += HandleTreasureRequested;
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDamaged -= HandlePlayerDamaged;
                playerHealth.OnDied -= HandlePlayerDied;
            }

            if (weaponController != null)
            {
                weaponController.OnFired -= HandleWeaponFired;
                weaponController.OnReloadStarted -= HandleReloadStarted;
                weaponController.OnDryFire -= HandleDryFire;
            }

            if (meleeController != null)
            {
                meleeController.OnMeleePerformed -= HandleMeleePerformed;
            }

            if (playerDash != null)
            {
                playerDash.OnDashStarted -= HandleDashStarted;
            }

            if (gameManager != null)
            {
                gameManager.OnGameStateChanged -= HandleGameStateChanged;
            }

            if (pickupCollector != null)
            {
                pickupCollector.OnPickupCollected -= HandlePickupCollected;
            }

            if (experienceManager != null)
            {
                experienceManager.OnLevelUp -= HandleLevelUp;
            }

            if (spawnManager != null)
            {
                spawnManager.OnEnemySpawned -= HandleEnemySpawned;
            }

            if (waveManager != null)
            {
                waveManager.OnWaveStarted -= HandleWaveStarted;
                waveManager.OnWaveCompleted -= HandleWaveCompleted;
            }

            if (shopManager != null)
            {
                shopManager.OnPurchaseCompleted -= HandlePurchaseCompleted;
            }

            if (treasureManager != null)
            {
                treasureManager.OnRewardOffered -= HandleRewardOffered;
            }

            GameEvents.EnemyDied -= HandleEnemyDied;
            GameEvents.TreasureRequested -= HandleTreasureRequested;

            UnsubscribeAllEnemies();
        }

        // ------------------------------------------------------------------
        // 玩家 / 武器 / 拾取 / 成长
        // ------------------------------------------------------------------

        private void HandlePlayerDamaged(int amount)
        {
            AudioManager.PlaySfx(SfxId.PlayerHurt);
        }

        private void HandlePlayerDied()
        {
            AudioManager.PlaySfx(SfxId.PlayerDie);
        }

        private void HandleWeaponFired(WeaponDefinition definition)
        {
            // 每把武器在 WeaponDefinition.fireSfx 中配置自己的开火音效（新增枪械无需改这里）
            if (definition != null)
            {
                AudioManager.PlaySfx(definition.FireSfx);
            }
        }

        private void HandleReloadStarted()
        {
            AudioManager.PlaySfx(SfxId.Reload);
        }

        private void HandleDryFire()
        {
            AudioManager.PlaySfx(SfxId.DryFire);
        }

        private void HandleMeleePerformed(int hitCount)
        {
            AudioManager.PlaySfx(hitCount > 0 ? SfxId.MeleeHit : SfxId.MeleeSwing);
        }

        private void HandleDashStarted(Vector2 direction)
        {
            AudioManager.PlaySfx(SfxId.Dash);
        }

        private void HandleGameStateChanged(GameState previousState, GameState newState)
        {
            if (newState == GameState.Victory)
            {
                AudioManager.PlaySfx(SfxId.Victory);
            }
        }

        private void HandlePickupCollected(PickupType type, int amount)
        {
            switch (type)
            {
                case PickupType.Coin:
                    AudioManager.PlaySfx(SfxId.Coin);
                    break;
                case PickupType.Experience:
                    AudioManager.PlaySfx(SfxId.Experience);
                    break;
                case PickupType.Ammo:
                    AudioManager.PlaySfx(SfxId.AmmoPickup);
                    break;
                case PickupType.Health:
                    AudioManager.PlaySfx(SfxId.Heal);
                    break;
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            AudioManager.PlaySfx(SfxId.LevelUp);
        }

        // ------------------------------------------------------------------
        // 敌人：生成时订阅受击，死亡时解除并播放死亡音效
        // ------------------------------------------------------------------

        private void HandleEnemySpawned(EnemyController enemy)
        {
            if (enemy == null)
            {
                return;
            }

            var enemyHealth = enemy.GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                // 先减后加：池化敌人复用时会再次触发 OnEnemySpawned，避免重复订阅导致一次受击响两声
                enemyHealth.OnEnemyDamaged -= HandleEnemyDamaged;
                enemyHealth.OnEnemyDamaged += HandleEnemyDamaged;
            }

            var skillRunner = enemy.GetComponent<EnemySkillRunner>();
            if (skillRunner != null)
            {
                skillRunner.OnSkillCast -= HandleEnemySkillCast;
                skillRunner.OnSkillCast += HandleEnemySkillCast;
            }
        }

        private void HandleEnemySkillCast(SfxId sfx)
        {
            if (sfx != SfxId.None)
            {
                AudioManager.PlaySfx(sfx);
            }
        }

        private void HandleEnemyDamaged(EnemyHealth enemy)
        {
            if (Time.unscaledTime - _lastHitSoundTime < hitSoundMinInterval)
            {
                return;
            }

            _lastHitSoundTime = Time.unscaledTime;
            AudioManager.PlaySfx(SfxId.HitEnemy);
        }

        private void HandleEnemyDied(GameObject enemyObject)
        {
            if (enemyObject != null)
            {
                var enemyHealth = enemyObject.GetComponent<EnemyHealth>();
                if (enemyHealth != null)
                {
                    enemyHealth.OnEnemyDamaged -= HandleEnemyDamaged;
                }

                var skillRunner = enemyObject.GetComponent<EnemySkillRunner>();
                if (skillRunner != null)
                {
                    skillRunner.OnSkillCast -= HandleEnemySkillCast;
                }
            }

            AudioManager.PlaySfx(SfxId.EnemyDie);
        }

        private void UnsubscribeAllEnemies()
        {
            // 场景卸载时池化敌人可能仍处于禁用状态，用 FindObjectsOfType(includeInactive) 一并解除
            EnemyHealth[] enemies = FindObjectsOfType<EnemyHealth>(includeInactive: true);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null)
                {
                    enemies[i].OnEnemyDamaged -= HandleEnemyDamaged;
                }
            }

            EnemySkillRunner[] skillRunners = FindObjectsOfType<EnemySkillRunner>(includeInactive: true);
            for (int i = 0; i < skillRunners.Length; i++)
            {
                if (skillRunners[i] != null)
                {
                    skillRunners[i].OnSkillCast -= HandleEnemySkillCast;
                }
            }
        }

        // ------------------------------------------------------------------
        // 波次 / 商店 / 宝箱
        // ------------------------------------------------------------------

        private void HandleWaveStarted(int wave)
        {
            AudioManager.PlaySfx(SfxId.WaveStart);
        }

        private void HandleWaveCompleted(int wave)
        {
            AudioManager.PlaySfx(SfxId.WaveComplete);
        }

        private void HandlePurchaseCompleted(ShopItemDefinition item, PurchaseResult result)
        {
            // 付费购买与宝箱免费领取（ClaimFree 内部广播）共用这一条反馈
            AudioManager.PlaySfx(result.Success ? SfxId.Purchase : SfxId.PurchaseFail);
        }

        private void HandleRewardOffered(ShopItemDefinition reward)
        {
            AudioManager.PlaySfx(SfxId.TreasureOpen);
        }

        private void HandleTreasureRequested(Vector3 position)
        {
            AudioManager.PlaySfx(SfxId.TreasureDrop);
        }
    }
}
