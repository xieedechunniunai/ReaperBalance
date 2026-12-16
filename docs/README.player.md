# ReaperBalance · 收割者纹章增强

装备收割者纹章后，蓄力攻击会变成十字斩。**不用先去圣堡**。招式会在后台加载，就绪前仍可使用原版蓄力攻击。

## 玩法与设置

- 按 **F8** 打开配置面板。关闭「启用十字斩」即可保留原版蓄力技，其他增强可以继续使用。
- 十字斩保留两段命中判定，沿用游戏的蓄力附魔规则，支持盐、火盐和毒盐。
- 可分别调整普攻、下劈、十字斩和眩晕倍率，也可改变十字斩的大小。
- 收割模式的持续时间、丝球掉落和吸引范围均可调整。独立暴击判定默认关闭。

使用 ModMenu 的玩家也可以通过 Mod Options 修改设置。若快捷键冲突，请修改 `BepInEx/config/ReaperBalance.cfg` 中的 `ConfigPanelKey`。

## 安装

用 r2modman 安装时选择 Thunderstore 包。手动安装时，请先安装 [BepInExPack Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)，再把含有 `ReaperBalance.dll` 的模组文件夹放到 `BepInEx/plugins`。更新时只保留一份 DLL。

---

# ReaperBalance

Equip the Reaper Crest to replace your charged attack with Cross Slash. **You can use it before visiting the Citadel.** The original charged attack remains available while the game loads the effect.

## Playing and configuring

- Press **F8** to open the settings panel. Turn off Cross Slash to keep the original charged attack alongside the other enhancements.
- Both hits use the game's nail-art imbuements, including Salt, Fire Salt and Poison Salt.
- Adjust normal attacks, down slashes, Cross Slash size and damage, and stun damage.
- Tune Reaper mode duration, silk drops and attraction. Optional critical hits are off by default.

ModMenu users can also change settings through Mod Options. Rebind the panel with `ConfigPanelKey` in `BepInEx/config/ReaperBalance.cfg`.

## Installation

Use the Thunderstore package with r2modman. For manual installation, install [BepInExPack Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) and place the folder containing `ReaperBalance.dll` in `BepInEx/plugins`. Keep only one copy of the DLL.
