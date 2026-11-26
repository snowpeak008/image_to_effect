# 执行任务：素材兼容性实测 + 参数 JSON 导出/回写工具

## 背景
Tony 已拍板走素材路线：拿现成特效素材，通过拆零件、调参数、换贴图做二次开发。用途 A：只在自己的游戏或项目里用，**素材不得进公开仓库**。
调研结论：`.ffpane/briefs/result-vfx-asset-sources.md`。决定：`.ffpane/briefs/plan-next-step-asset-route.md`（选项 1）。

## 环境
- Unity：`E:\workwork\steamgamework\unit\2022.3.62f3c1\Editor\Unity.exe`（2022.3.62f3c1，URP 14.0.12）
- 原沙盒：`vfx-lab/`，**只读，不许改**。里面已经导入了 Tony 下的两个免费包：`Assets/Hun0FX`（FreeStylizedVFX Fire Pack）、`Assets/Vefects`（Stylized Fire - URP）；另有 `Packages/jp.co.cyberagent.nova`（NOVA shader）。
- Asset Store 下载缓存：`%APPDATA%\Unity\Asset Store-5.x\<发布者>\...\*.unitypackage`

## 只改这些
- **新建** `vfx-lab-assets/`（仓库根下，和 `vfx-lab/` 同级），是 `vfx-lab/` 的副本：复制时排除 `Library/`、`Logs/`、`Temp/`、`UserSettings/`，由 Unity 重新生成。
- 只在 `vfx-lab-assets/` 内读写。
- **不准**改 `vfx-lab/`、`project/`、`.gitignore`、`docs/` 以及仓库里其他任何文件。
- **不准**做 git 还原、stash、reset、clean、commit、push；不删范围外的文件。
- 用 Unity（含 batchmode）前先 `ffpane_lock` 拿锁 `unity`，用完放锁。排队时结束本轮，等提醒。

## 阶段 1（现在就能做，不依赖 Tony 下载）
1. 建副本工程，用 batchmode 打开一次，确认能编译、URP 正常。
2. 在副本中加 `com.unity.visualeffectgraph` **14.0.12**（和 URP 对齐），导入它的 **VFX Graph Additions** 样例（从 PackageCache 的 `Samples~` 复制到 `Assets/Samples/...` 也行）。
3. 写参数工具，放 `vfx-lab-assets/Assets/Editor/VfxParamTool/`：
   - **导出**：选中 prefab，或用命令行传入 prefab 路径，导出一份 JSON，包含：
     - 每个 ParticleSystem 各模块的参数（建议用 SerializedObject 遍历，覆盖全，曲线和渐变要可读）；
     - Renderer 用的材质及其 Shader 属性（颜色、浮点、贴图引用用 GUID 加路径）；
     - VisualEffect 组件的 exposed 属性（VFX Graph 图内部结构不做，只做 exposed）。
     - JSON 里带层级路径，保证能定位回原对象。
   - **回写**：读 JSON 写回 prefab 的**副本**（`原名_mod.prefab`），不覆盖原 prefab；材质也写到副本材质。
   - 提供 batchmode 入口（`-executeMethod`），能从命令行导出和回写。
   - **自测**：
     - 往返：导出后不改直接回写，再导出，两份 JSON 一致（允许列出无法往返的字段，但要说明原因）；
     - 改值：改几个参数（起始颜色、发射速率、大小、贴图），回写后截图前后对比，能看到变化。
4. 兼容性实测工具：batchmode 把指定 prefab 放进标准测试场景（黑背景、URP、开 Bloom、HDR 开启），播放到若干时间点截图。截图存 `vfx-lab-assets/Reports/compat/<包名>/`。
5. 用 Hun0FX、Vefects、VFX Graph Additions 三个包跑实测。每个包记录：导入报错、编译错误、粉材质数量、Bloom/HDR 有没有反应、截图路径。

## 阶段 2（等 Tony 下载）
Tony 会下载以下素材。阶段 1 做完后检查是否已到位；没到就报 progress 说明在等，然后结束本轮。
- Unity **Particle Pack**（Asset Store 缓存）。**注意：它会覆盖 ProjectSettings。** 导入前先备份 `ProjectSettings/`，导入后 diff 并恢复，被覆盖的项写进报告。
- **SOLODREAM Free Fireball Pack**（Asset Store 缓存）
- **Hovl Magic Effects FREE**（Asset Store 缓存）
- **Brackeys VFX Bundle**：zip 在 `_asset_inbox/brackeys/`。解压到它自己的新空目录再挑贴图导入；只导图片，不执行包里任何脚本。

逐包导入副本工程，跑同样的实测和参数工具往返。

## 交付
- 汇总报告：`vfx-lab-assets/Reports/SUMMARY.md`。每个包一行：能否直接用、问题、修复方式、截图路径；另写参数工具的用法和已知限制。
- 副本里的 `README.md` 改写，说明这是素材路线的工程，**允许使用 flipbook 和贴图**（和 `vfx-lab/` 的旧限制区分开）。
- 素材许可记录：`vfx-lab-assets/Reports/LICENSES.md`。每个包写来源 URL、许可、下载日期。
- 完成后 `ffpane_report` done，附 SUMMARY 路径。阶段 1 做完先报一次 progress。
