# vfx-lab Unity 沙盒搭建记录

日期：2026-09-15。本卡只搭独立沙盒，不交付任何具体特效。未提交、未 push、未改 git config。

## 路径

| 项 | 路径 |
| --- | --- |
| 沙盒工程 | `d:\WorkWork\Assist\image_to_smart\vfx-lab\` |
| 主工程（只读对照，未改） | git `HEAD:project/`（工作区当时无 `project/` 目录） |
| Editor | `E:\workwork\steamgamework\unit\2022.3.62f3c1\Editor\Unity.exe` |
| 创建日志 | `research/unity-lab-create.log` |
| URP 解析日志 | `research/unity-lab-urp-resolve.log` |

创建前 `vfx-lab/` 不存在，不是已有 Unity 工程，因此执行了 `-createProject`，未覆盖。

## 版本

- `vfx-lab/ProjectSettings/ProjectVersion.txt`：`m_EditorVersion: 2022.3.62f3c1`（revision `1623fc0bbb97`）
- `-createProject` batchmode：exit 0，约 45 s（本机热启动，未超过 3 分钟）

## URP

主工程 `HEAD:project/Packages/manifest.json` 声明：

`com.unity.render-pipelines.universal`: **14.0.12**

沙盒已对齐同一版本：

- `vfx-lab/Packages/manifest.json` 显式依赖 `14.0.12`
- `packages-lock.json`：`universal` / `core` / `shadergraph` = 14.0.12；`universal-config` = 14.0.10（与主工程 lock 一致，builtin）
- 未加入 `com.vfxcomposer.unity`（沙盒自包含，不链主工程本地包）
- `GraphicsSettings.m_CustomRenderPipeline` 指向 `Assets/Settings/UniversalRP.asset`（guid `3bbde151d238534438295c4d785132a6`）
- 当前 Quality 档的 `customRenderPipeline` 已指向同一资产；其余 Quality 档仍为 `{fileID: 0}`，回落到 Graphics 默认管线

## 改动清单

| 路径 | 说明 |
| --- | --- |
| `vfx-lab/` | Unity `-createProject` 生成的独立工程 |
| `vfx-lab/Packages/manifest.json` | 增加 URP 14.0.12 |
| `vfx-lab/Packages/packages-lock.json` | 二次打开后解析 |
| `vfx-lab/README.md` | 沙盒边界：自包含、禁序列帧、不碰 `project/`、暂不实现特效 |
| `vfx-lab/Assets/VFX/_README.txt` | 空实验根说明 |
| `vfx-lab/Assets/Editor/VfxLabUrpBootstrap.cs` | 一次性挂 URP 资产，不创建特效 |
| `vfx-lab/Assets/Settings/UniversalRP.asset` | 最小 URP 资产 |
| `vfx-lab/Assets/Settings/UniversalRenderer.asset` | Forward renderer |
| `vfx-lab/Assets/UniversalRenderPipelineGlobalSettings.asset` | URP 14 全局设置（Editor 生成） |
| `.gitignore` | 追加 `/vfx-lab/{Library,Temp,Logs,obj}` |
| `research/unity-lab-create.log` | `-createProject` 原文日志 |
| `research/unity-lab-urp-resolve.log` | URP 解析 + bootstrap |
| `research/unity-lab-setup.md` | 本文件 |

**未改** `project/` 下任何文件。未 commit。

## 命令

创建（PowerShell 5.1，无 `&&`）：

```
Unity.exe -batchmode -nographics -quit -createProject <vfx-lab> -logFile <research/unity-lab-create.log>
```

URP 解析（首次因残留实例锁失败，结束卡住的 batchmode PID 并删除 `Temp/UnityLockfile` 后重试，exit 0）：

```
Unity.exe -batchmode -nographics -quit -projectPath <vfx-lab> -executeMethod VfxLabUrpBootstrap.Apply -logFile <research/unity-lab-urp-resolve.log>
```

## 已知限制

1. **无特效**：没有预制体、专用 shader、序列帧、编译器产物。`Assets/VFX/` 只有说明。
2. **不链生产包**：没有 `com.vfxcomposer.unity`，不能在此沙盒跑主工程 Compiler/Recipe。
3. **gitignore 仅按任务追加四项**：`Library` / `Temp` / `Logs` / `obj`。`UserSettings/`、根级 `.csproj` / `.sln` 未忽略，克隆后可能出现本机噪音。
4. **Quality 档未全员绑 URP**：仅当前档写入了 `customRenderPipeline`；未绑档依赖 Graphics 默认管线。
5. **工作区主工程缺失**：搭建时 `project/` 工作树不存在（git 里仍有删除记录，属既有状态）。URP 版本从 `git show HEAD:project/Packages/manifest.json` 读取，未检出或改写 `project/`。
6. **二次打开曾撞锁**：第一次 URP 解析遇到「另一 Unity 实例打开了此项目」并 crash hang；只结束了本次失败的 batchmode 进程，未动其他工程。
7. **包注册表**：本机中国版 Editor 将 registry 包解析到 `https://packages.unity.cn`（与主工程 lock 一致）。
8. **覆盖面**：本卡交付物 = 独立沙盒工程本身，不是任何特效样本。
