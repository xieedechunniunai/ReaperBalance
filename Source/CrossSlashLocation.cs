using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace ReaperBalance.Source;

/// <summary>从游戏的 Addressables 目录取出十字斩及其依赖。查询场景目录不会实例化场景。</summary>
internal static class CrossSlashLocation
{
    internal const string Name = "Song Knight CrossSlash Friendly";
    internal const string Path = "Assets/Prefabs/Hornet Enemies/" + Name + ".prefab";
    private const string MainBundle = "localpoolprefabs_assets_areasong.bundle";

    // 取自该预制体的预加载表及其材质、图集的间接引用。Song Knight 动画放在 AreaAqueduct。
    // 使用目录中已有的位置和提供程序，保留本体的路径解析、哈希和引用计数。
    private static readonly HashSet<string> Dependencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "sharedeffects_assets_all.bundle",
        "core_glows.spriteatlas.bundle",
        "tk2dcollections_assets_areasong.bundle",
        "sfxstatic_assets_areasong.bundle",
        "damages.bundle",
        "tk2danimations_assets_areaaqueduct.bundle",
        "shaders_assets_all.bundle",
        "textures_assets_.bundle",
    };

    internal static IResourceLocation? Resolve()
    {
        foreach (var catalog in Addressables.ResourceLocators)
        {
            // 若后续游戏直接公开预制体地址，优先交由游戏解析依赖。
            if (catalog.Locate(Path, typeof(GameObject), out var direct) && direct.Count > 0)
                return direct[0];

            foreach (var key in new[] { "GlobalPool", "Hero_Hornet", "Scenes/Song_01" })
            {
                if (!catalog.Locate(key, null, out var locations)) continue;
                foreach (var location in locations)
                {
                    var resolved = FromDependencies(location);
                    if (resolved != null) return resolved;
                }
            }
        }
        return null;
    }

    private static IResourceLocation? FromDependencies(IResourceLocation root)
    {
        if (!root.HasDependencies) return null;
        IResourceLocation? main = null;
        var selected = new List<IResourceLocation>();
        foreach (var dependency in root.Dependencies)
        {
            var id = dependency.InternalId;
            int slash = Math.Max(id.LastIndexOf('/'), id.LastIndexOf('\\'));
            var file = id.Substring(slash + 1);
            if (string.Equals(file, MainBundle, StringComparison.OrdinalIgnoreCase))
                main = dependency;
            else if (Dependencies.Contains(file) ||
                     file.EndsWith("_monoscripts.bundle", StringComparison.OrdinalIgnoreCase) ||
                     file.EndsWith("_unitybuiltinassets.bundle", StringComparison.OrdinalIgnoreCase))
                selected.Add(dependency);
        }

        if (main == null) return null;
        // BundledAssetProvider 只从第一个包找预制体，其余包提供引用。
        selected.Insert(0, main);
        return new ResourceLocationBase("ReaperBalance/CrossSlash", Path, root.ProviderId,
            typeof(GameObject), selected.ToArray());
    }
}
