using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ReaperBalance.Source.Behaviours;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ReaperBalance.Source;

/// <summary>丝球来自游戏全局池。十字斩在装备收割者且开关启用时单独申请。</summary>
internal sealed class AssetManager : MonoBehaviour
{
    private const string SilkName = "Reaper Silk Bundle";
    private const string SilkPath = "Assets/Prefabs/Items/Reaper Silk Bundle.prefab";
    private readonly HashSet<int> _inspectedSilkBundles = new();
    private GameObject _assetPool = null!;
    private bool _initialized;
    private bool _initializing;
    private AsyncOperationHandle<GameObject> _crossSlashHandle;
    private bool _loadingSlash;
    private float _retryAt;

    public GameObject? SilkPrefab { get; private set; }
    public GameObject? CrossSlashTemplate { get; private set; }

    private void Awake()
    {
        _assetPool = new GameObject("AssetPool");
        _assetPool.transform.SetParent(transform, false);
        _assetPool.SetActive(false);
        StartCoroutine(Initialize());
    }

    public bool IsInitialized() => _initialized;
    public bool HasMissingAssets() => SilkPrefab == null ||
        (ChangeReaper.WantsCrossSlash && CrossSlashTemplate == null && !_loadingSlash);

    public IEnumerator Initialize()
    {
        if (_initializing) yield break;
        _initializing = true;
        yield return null;
        try
        {
            if (SilkPrefab == null)
                SilkPrefab = FindLoaded(SilkName, SilkPath, _inspectedSilkBundles);
        }
        finally
        {
            _initializing = false;
            _initialized = true;
        }
        RefreshReaper();
    }

    public void RequestCrossSlash()
    {
        if (CrossSlashTemplate != null || _loadingSlash || !ChangeReaper.WantsCrossSlash ||
            Time.realtimeSinceStartup < _retryAt) return;

        _loadingSlash = true;
        StartCoroutine(LoadCrossSlash());
    }

    private IEnumerator LoadCrossSlash()
    {
        try
        {
            var location = CrossSlashLocation.Resolve();
            if (location != null)
            {
                _crossSlashHandle = Addressables.LoadAssetAsync<GameObject>(location);
                Log.Debug($"正在请求十字斩，目录依赖数 {location.Dependencies?.Count ?? 0}");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"十字斩资源请求失败。{ex.Message}");
        }

        // 不阻塞输入或原版蓄力。即使没有目录项也延迟一帧，避免递归刷新。
        if (_crossSlashHandle.IsValid()) yield return _crossSlashHandle;
        else yield return null;

        _loadingSlash = false;
        // 申请期间可切换纹章或关闭开关。旧请求不得重新挂上攻击动作。
        if (!ChangeReaper.WantsCrossSlash || GetComponent<ChangeReaper>() == null)
        {
            ReleaseSlash();
            yield break;
        }

        GameObject? source = null;
        if (_crossSlashHandle.IsValid() && _crossSlashHandle.Status == AsyncOperationStatus.Succeeded)
            source = _crossSlashHandle.Result;
        if (source == null)
        {
            ReleaseSlash();
            // 旧目录或其他模组改变了打包方式时，兼容已加载的同名预制体。
            source = FindLoaded(CrossSlashLocation.Name, CrossSlashLocation.Path);
        }
        if (source == null)
        {
            _retryAt = Time.realtimeSinceStartup + 1f;
            Log.Warn("暂时无法取得十字斩，保留原版蓄力攻击，后续换场景或换装时重试。");
            yield break;
        }

        try
        {
            // 先放在禁用的根节点下，避免模板触发 OnEnable、音效或伤害。
            var template = Instantiate(source, _assetPool.transform, false);
            template.SetActive(false);
            template.name = "Song Knight CrossSlash Cached";
            CrossSlashTemplate = template;
        }
        catch (Exception ex)
        {
            ReleaseSlash();
            _retryAt = Time.realtimeSinceStartup + 1f;
            Log.Warn($"十字斩模板创建失败，保留原版蓄力攻击。{ex}");
            yield break;
        }

        Log.Info(_crossSlashHandle.IsValid() ? "十字斩已通过 Addressables 加载。" : "已复用游戏中的十字斩。");
        RefreshReaper();
    }

    private void RefreshReaper()
    {
        var changes = GetComponent<ChangeReaper>();
        if (changes != null) changes.ApplyAllChanges();
    }

    private static GameObject? FindLoaded(string name, string path, HashSet<int>? inspected = null)
    {
        var bundles = AssetBundle.GetAllLoadedAssetBundles();
        foreach (var bundle in bundles)
        {
            if (bundle == null || bundle.isStreamedSceneAssetBundle) continue;
            try
            {
                if (!bundle.Contains(path)) continue;
                var hit = bundle.LoadAsset<GameObject>(path);
                if (hit != null) return hit;
            }
            catch (Exception ex) { Log.Debug($"读取 {name} 失败。{ex.Message}"); }
        }
        // 仅在完整路径失效时按精确文件名兼容旧版资源路径。
        foreach (var bundle in bundles)
        {
            if (bundle == null || bundle.isStreamedSceneAssetBundle ||
                (inspected != null && !inspected.Add(bundle.GetInstanceID()))) continue;
            try
            {
                foreach (var entry in bundle.GetAllAssetNames())
                {
                    if (!string.Equals(Path.GetFileNameWithoutExtension(entry), name, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var hit = bundle.LoadAsset<GameObject>(entry);
                    if (hit != null) return hit;
                }
            }
            catch (Exception ex) { Log.Debug($"跳过资源包 {bundle.name}。{ex.Message}"); }
        }
        return null;
    }

    public void CleanupAssetPool()
    {
        StopAllCoroutines();
        _initializing = _initialized = _loadingSlash = false;
        _retryAt = 0f;
        SilkPrefab = null;
        _inspectedSilkBundles.Clear();
        if (CrossSlashTemplate != null) Destroy(CrossSlashTemplate);
        CrossSlashTemplate = null;
        ReleaseSlash();
    }

    // 普通切场及临时换装期间保留本局引用，防止仍在播放的特效丢材质。
    // 只释放自己申请的句柄，绝不手动卸载游戏持有的共享包。
    private void ReleaseSlash()
    {
        if (_crossSlashHandle.IsValid()) Addressables.Release(_crossSlashHandle);
        _crossSlashHandle = default;
    }

    private void OnDestroy() => ReleaseSlash();
}
