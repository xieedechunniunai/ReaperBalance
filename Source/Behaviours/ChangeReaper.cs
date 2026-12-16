using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
namespace ReaperBalance.Source.Behaviours;

/// <summary>
/// Component that modifies Reaper-related behavior and assets.
/// </summary>
internal sealed class ChangeReaper : MonoBehaviour
{
    private HeroController _heroController = null!;
    private AssetManager _assetManager = null!;
    internal static bool WantsCrossSlash => Plugin.IsReaperBalanceEnabled && Plugin.EnableCrossSlash.Value &&
        GlobalSettings.Gameplay.ReaperCrest != null && GlobalSettings.Gameplay.ReaperCrest.IsEquipped;
    private readonly Dictionary<DamageEnemies, (float Damage, float Stun)> _originalDamage = new();
    private FsmState? _slashState;
    private CrossSlashAction? _crossSlash;
    private bool _ready;
    private bool _silkInstalled;

    private IEnumerator Start()
    {
        _assetManager = GetComponent<AssetManager>();
        if (_assetManager == null) yield break;
        while (!_assetManager.IsInitialized() || HeroController.instance == null)
            yield return null;
        _ready = true;
        ApplyAllChanges();
        if (_assetManager.HasMissingAssets())
        {
            // 游戏可能在换装/进场后的若干帧才完成资源池加载。
            yield return new WaitForSecondsRealtime(1f);
            if (_assetManager.HasMissingAssets()) _assetManager.StartCoroutine(_assetManager.Initialize());
        }
    }

    public void ApplyAllChanges()
    {
        if (!_ready || !Plugin.IsReaperBalanceEnabled) return;
        var hero = HeroController.instance;
        if (hero == null) return;
        if (_heroController != hero)
        {
            ResetHeavyAttackModifiers();
            ResetNormalAttackModifiers();
            _heroController = hero;
        }

        ModifyReaperNormal();
        if (!_silkInstalled) ModifyReaperSilk();
        if (WantsCrossSlash && PrepareCrossSlash())
            ModifyReaperHeavy();
        else if (_crossSlash != null)
            ResetHeavyAttackModifiers();
    }

    private bool PrepareCrossSlash()
    {
        var cached = _assetManager.CrossSlashTemplate;
        if (cached == null)
        {
            _assetManager.RequestCrossSlash();
            return false;
        }
        try
        {
            cached.transform.localScale = Vector3.one * Plugin.CrossSlashScale.Value;
            ConfigureCrossSlashDamagers(cached);
            return true;
        }
        catch (System.Exception ex)
        {
            Log.Warn($"十字斩预制体不兼容，使用原版蓄力斩。{ex.Message}");
            return false;
        }
    }

    private bool TrySpawnCrossSlash()
    {
        if (!_ready || !WantsCrossSlash ||
            _heroController == null || _heroController != HeroController.instance) return false;
        var cached = _assetManager.CrossSlashTemplate;
        if (cached == null) return false;

        var instance = Instantiate(cached, _heroController.gameObject.transform.position, GetSpawnRotation());
        try
        {
            // 元素必须在激活判定之前写好。额外毒、电跳数由 DamageEnemies 实时读取。
            var source = _heroController.NailImbuement;
            if (source != null && NailArtImbuement.TryRead(source, out var element, out var config))
            {
                foreach (var damage in instance.GetComponentsInChildren<DamageEnemies>(true))
                {
                    damage.NailElement = element;
                    damage.NailImbuement = config;
                }
                if (config != null) ApplyCrossSlashImbuementVisuals(instance, config);
            }
            instance.SetActive(true);
            return true;
        }
        catch
        {
            Destroy(instance);
            throw;
        }
    }

    /// <summary>
    /// 将 Imbuement 的视觉效果（刀光 tint、SlashEffect）应用到十字斩实例。
    /// 仅处理：本体 + Sharp Flash / Sharp Flash (1)；不会修改 White Flash R。
    /// </summary>
    private static void ApplyCrossSlashImbuementVisuals(GameObject crossSlashInstance, NailImbuementConfig imbuementConfig)
    {
        if (crossSlashInstance == null || imbuementConfig == null)
        {
            return;
        }

        try
        {
            // 1) 刀光 tint：本体 + 两个 Sharp Flash
            Color tint = imbuementConfig.NailTintColor;
            TryTintTk2dSprite(crossSlashInstance.transform, tint);

            Transform sharpFlash0 = crossSlashInstance.transform.Find("Sharp Flash");
            if (sharpFlash0 != null)
            {
                TryTintTk2dSprite(sharpFlash0, tint);
            }

            Transform sharpFlash1 = crossSlashInstance.transform.Find("Sharp Flash (1)");
            if (sharpFlash1 != null)
            {
                TryTintTk2dSprite(sharpFlash1, tint);
            }

            // 2) SlashEffect：出刀时生成一次（不需要额外音效）
            GameObject slashEffectPrefab = imbuementConfig.SlashEffect;
            if (slashEffectPrefab != null)
            {
                GameObject fx = Instantiate(slashEffectPrefab, crossSlashInstance.transform);
                fx.transform.localPosition = Vector3.zero;
                fx.transform.localRotation = Quaternion.identity;
                fx.transform.localScale = Vector3.one;
                fx.SetActive(true);
            }
        }
        catch (System.Exception e)
        {
            // 视觉失败不应影响伤害逻辑
            Log.Debug($"Failed to apply CrossSlash imbuement visuals: {e.Message}");
        }
    }

    private static void TryTintTk2dSprite(Transform target, Color tint)
    {
        if (target == null)
        {
            return;
        }

        // tk2dSprite 在游戏侧存在；如果此对象没有则跳过
        var sprite = target.GetComponent<tk2dSprite>();
        if (sprite != null)
        {
            sprite.color = tint;
        }
    }

    private Quaternion GetSpawnRotation()
    {

        // 获取英雄的transform
        Transform heroTransform = HeroController.instance.gameObject.transform;

        // 检查英雄的朝向 - 通过localScale.x的正负来判断
        // 通常：localScale.x > 0 表示朝右，localScale.x < 0 表示朝左
        float heroScaleX = heroTransform.localScale.x;

        if (heroScaleX < 0) // 英雄朝右
        {
            // 英雄朝右时，让CrossSlash也朝右
            // 通常需要绕Y轴旋转180度来面向右侧
            return Quaternion.Euler(0, 180, 0);
        }
        else if (heroScaleX > 0) // 英雄朝左
        {
            // 英雄朝左时，使用默认朝向（通常是朝左）
            return Quaternion.identity;
        }
        else // 无法确定方向，使用默认
        {
            Log.Warn("Cannot determine hero facing direction, using default rotation");
            return Quaternion.identity;
        }
    }

    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo? DirectionOverride = typeof(DamageEnemies).GetField("directionSourceOverride", InstanceFields);
    private static readonly object? CircleDirection = DirectionOverride?.FieldType.GetField("CircleDirection")?.GetValue(null);
    private static readonly FieldInfo? HeroDamage = typeof(DamageEnemies).GetField("isHeroDamage", InstanceFields);

    private void ConfigureCrossSlashDamagers(GameObject prefab)
    {
        ConfigureSingleCrossSlashDamager(prefab, "Damager1");
        ConfigureSingleCrossSlashDamager(prefab, "Damager2");
    }

    private void ConfigureSingleCrossSlashDamager(GameObject prefab, string damagerName)
    {
        var node = prefab.transform.Find(damagerName);
        var targetDamager = node != null ? node.GetComponent<DamageEnemies>() : null;
        if (targetDamager == null) throw new System.InvalidOperationException($"Missing {damagerName}");
        var damagerObject = targetDamager.gameObject;
        damagerObject.tag = "Nail Attack";

        // 显式设置公开属性
        targetDamager.useNailDamage = true;
        targetDamager.nailDamageMultiplier = Plugin.CrossSlashDamage.Value;
        targetDamager.attackType = AttackTypes.Heavy;
        
        // 十字斩基础 stunDamage 为 1，乘以配置的倍率
        float baseStunDamage = 1f;
        targetDamager.stunDamage = baseStunDamage * Plugin.StunDamageMultiplier.Value;
        targetDamager.canWeakHit = false;
        targetDamager.magnitudeMult = 1f;
        targetDamager.direction = 0f;
        targetDamager.moveDirection = false;

        targetDamager.SetSilkGenerationFull();
        // 枚举按名称解析，避免本体插入枚举成员时把击退方向写成其他模式。
        if (DirectionOverride != null && CircleDirection != null)
            DirectionOverride.SetValue(targetDamager, CircleDirection);
        HeroDamage?.SetValue(targetDamager, true);

        // 0.2.x 实际一直沿用预制体的 true。两个伤害体必须都能命中同一个目标。
        targetDamager.ignoreInvuln = true;
    }

    private void ModifyReaperHeavy()
    {
        var arts = _heroController.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Nail Arts");
        var state = arts?.FsmStates.FirstOrDefault(s => s.Name == "Do Slash");
        if (state == null) return;
        if (state == _slashState && _crossSlash != null && state.Actions.Contains(_crossSlash)) return;
        ResetHeavyAttackModifiers();

        var actions = state.Actions.ToList();
        var activate = actions.OfType<ActivateGameObject>().Where(a =>
            a.gameObject?.GameObject?.Name == "Current Charge Slash" && a.activate.Value).ToArray();
        var start = actions.OfType<SendMessageV2>().Where(a =>
            a.gameObject?.GameObject?.Name == "Current Charge Slash" &&
            a.functionCall?.FunctionName == "OnSlashStarting").ToArray();
        if (activate.Length != 1 || start.Length != 1 || actions.IndexOf(activate[0]) >= actions.IndexOf(start[0]))
        {
            Log.Warn("Do Slash 动作已变化，保留原版蓄力斩。");
            return;
        }

        // PlayMaker 依序读取 Enabled。保留原动作和 ClearSaltHit 等 DLC 动作的相对顺序。
        _slashState = state;
        _crossSlash = new CrossSlashAction(this, activate[0], start[0]);
        actions.Insert(actions.IndexOf(activate[0]), _crossSlash);
        state.Actions = actions.ToArray();
    }

    private sealed class CrossSlashAction : FsmStateAction
    {
        private readonly ChangeReaper _reaper;
        private readonly FsmStateAction _activate;
        private readonly FsmStateAction _start;
        private bool _suppressed;

        public CrossSlashAction(ChangeReaper reaper, FsmStateAction activate, FsmStateAction start)
        {
            _reaper = reaper;
            _activate = activate;
            _start = start;
        }

        public override void OnEnter()
        {
            Restore();
            try
            {
                if (_reaper != null && _activate.Enabled && _start.Enabled && _reaper.TrySpawnCrossSlash())
                {
                    _suppressed = true;
                    _activate.Enabled = _start.Enabled = false;
                }
            }
            catch (System.Exception ex)
            {
                Source.Log.Error($"十字斩失败，本次使用原版攻击。{ex}");
            }
            finally { Finish(); }
        }

        public override void OnExit() => Restore();

        public void Restore()
        {
            if (!_suppressed) return;
            _activate.Enabled = _start.Enabled = true;
            _suppressed = false;
        }
    }

    private void ResetHeavyAttackModifiers()
    {
        _crossSlash?.Restore();
        if (_slashState != null && _crossSlash != null)
            _slashState.Actions = _slashState.Actions.Where(a => a != _crossSlash).ToArray();
        _slashState = null;
        _crossSlash = null;
    }

    private void ModifyReaperNormal()
    {
        var scythe = _heroController.gameObject.transform.Find("Attacks/Scythe");
        if (scythe == null) return;
        foreach (var hit in scythe.GetComponentsInChildren<DamageEnemies>(true))
        {
            if (!_originalDamage.TryGetValue(hit, out var original))
                _originalDamage[hit] = original = (hit.DamageMultiplier, hit.stunDamage);
            hit.DamageMultiplier = hit.name == "DownSlash New"
                ? Plugin.DownSlashMultiplier.Value : Plugin.NormalAttackMultiplier.Value;
            hit.stunDamage = original.Stun * Plugin.StunDamageMultiplier.Value;
        }
    }

    private void ResetNormalAttackModifiers()
    {
        foreach (var pair in _originalDamage)
        {
            if (pair.Key == null) continue;
            pair.Key.DamageMultiplier = pair.Value.Damage;
            pair.Key.stunDamage = pair.Value.Stun;
        }
        _originalDamage.Clear();
    }

    // 对象池会跨换装保留实例。只在 Collectable 阶段施加吸引力，不替换原版碰撞收集动作。
    private void ModifyReaperSilk()
    {
        var prefab = _assetManager.SilkPrefab;
        if (prefab == null) return;
        InstallAttraction(prefab);
        foreach (var body in Resources.FindObjectsOfTypeAll<Rigidbody2D>())
        {
            if (body != null && body.gameObject.scene.IsValid() &&
                body.name.StartsWith("Reaper Silk Bundle", System.StringComparison.Ordinal))
                InstallAttraction(body.gameObject);
        }
        _silkInstalled = true;
    }

    private static void InstallAttraction(GameObject target)
    {
        if (target.GetComponent<ReaperSilkRangeModifier>() == null)
            target.AddComponent<ReaperSilkRangeModifier>();
    }

    private sealed class ReaperSilkRangeModifier : MonoBehaviour
    {
        private PlayMakerFSM? _control;
        private Rigidbody2D? _body;
        private bool _attracting;
        private float _nextCheck;

        private void OnEnable()
        {
            _attracting = false;
            _nextCheck = 0f;
        }

        private void Start()
        {
            _control = GetComponents<PlayMakerFSM>().FirstOrDefault(f =>
                f.FsmStates.Any(state => state.Name == "Collectable"));
            _body = GetComponent<Rigidbody2D>();
            if (_control == null || _body == null) enabled = false;
        }

        private void Update()
        {
            if (_body == null || _control == null || !_control.isActiveAndEnabled ||
                _control.ActiveStateName != "Collectable")
            {
                _attracting = false;
                return;
            }
            var hero = HeroController.instance;
            if (hero == null || !Plugin.IsReaperBalanceEnabled || !Plugin.EnableSilkAttraction.Value ||
                GlobalSettings.Gameplay.ReaperCrest == null || !GlobalSettings.Gameplay.ReaperCrest.IsEquipped)
            {
                if (_attracting) _body.linearVelocity = Vector2.zero;
                _attracting = false;
                return;
            }
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.1f;
            Vector3 delta = hero.gameObject.transform.position - transform.position;
            if (delta.magnitude > Plugin.CollectRange.Value)
            {
                if (!_attracting) return;
                _body.linearVelocity = Vector2.Lerp(_body.linearVelocity, Vector2.zero, 2f * Time.deltaTime);
                if (_body.linearVelocity.sqrMagnitude < 0.01f)
                {
                    _body.linearVelocity = Vector2.zero;
                    _attracting = false;
                }
                return;
            }
            _attracting = true;
            float limit = Mathf.Max(0, Plugin.CollectMaxSpeed.Value);
            var next = Vector2.MoveTowards(_body.linearVelocity, delta.normalized * limit,
                Mathf.Max(0, Plugin.CollectAcceleration.Value) * Time.deltaTime);
            _body.linearVelocity = Vector2.ClampMagnitude(next, limit);
        }
    }

    public void ResetModifications()
    {
        StopAllCoroutines();
        _ready = false;
        ResetHeavyAttackModifiers();
        ResetNormalAttackModifiers();
        _silkInstalled = false;
    }
}
