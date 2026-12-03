# Image to Smart — Unity 6 无序列帧 VFX 稳定工作流

面向 **Unity 6 (`6000.3.24f1`) + URP 17** 的 **无序列帧（Flipbook-Free）实时特效开发管线**：以 **ParticleSystem + 程序化 3D Mesh + 单张无缝贴图（UV 流动 / 畸变 / 溶解 / Fresnel / 256×4 LUT 元素换色）** 为核心，零序列帧依赖、跨项目 UPM 本地复用、资产与代码严格分离。

> 当前里程碑：全 8 套无序列帧商业级 VFX（+ 1 套一键 LUT 换色 `Fireball_IceMod`）均已通过独立视觉 QA 签放（均分 `8.56/10`，`8.2~8.9/10`）、EditMode 单元测试 `14/14` 全绿、13 条 20fps 高清动态 GIF 与 `VFXShowcaseGallery.unity` 交互画廊全部落地。

---

## 一、直接看效果（13 条 20fps 高清动态 GIF）

所有成品动态预览位于本地沙盒目录 `vfx-lab-u6/Reports/showcase_gifs/`（由 `tools/gifgen` 暗底 Oklab 抗色带管线生成，20fps，零失真/零坏帧，清单见 `gif_manifest.json`）：

### 核心总览与对照 GIF（4 条）

| 文件名 | 内容说明 |
| :--- | :--- |
| `SHOWCASE_All8_Master_4x2.gif` | **全 8 套特效 4×2 同步总览墙**（推荐首看） |
| `SHOWCASE_Page1_Grid_2x2.gif` | Batch 1 四套特效 2×2 同步展板（火球 / 冰刺 / 弧斩 / 护盾） |
| `SHOWCASE_Page2_Grid_2x2.gif` | Batch 2 四套特效 2×2 同步展板（落雷 / 魔法阵 / 陨石 / 毒旋涡） |
| `SHOWCASE_1Click_LUT_Fire_vs_Ice.gif` | **一键 LUT 换元素对照**（`Fireball` vs `Fireball_IceMod` 同 Prefab 仅换色带） |

### 单特效高清循环 GIF（9 条，512×512 @ 20fps）

| 序号 | 文件名 | 对应特效 |
| :---: | :--- | :--- |
| 01 | `01_FX_U6_Fireball.gif` | 烈焰火球（火焰罩 + 拖尾 + 火星 + 热浪） |
| 01b | `01b_FX_U6_Fireball_IceMod.gif` | 寒冰火球（LUT 一键换元素变体） |
| 02 | `02_FX_U6_IceSpikeBurst.gif` | 寒冰尖刺爆发（3D 晶体 + 贴地深度交界 + 寒霜爆裂） |
| 03 | `03_FX_U6_ArcSlash.gif` | 弧形刀光斩击（扇形拖尾 + 尾部溶解拉丝） |
| 04 | `04_FX_U6_EnergyShield.gif` | 能量护盾（半球 Fresnel + 双层流纹 + 顶点波纹 + 地面交界线） |
| 05 | `05_FX_U6_LightningStrike.gif` | 落雷轰击（高能雷柱 + 地面冲击环 + 飞溅电弧） |
| 06 | `06_FX_U6_MagicCircleAura.gif` | 魔法阵光环（多层旋转符文环 + 上升能量柱） |
| 07 | `07_FX_U6_MeteorImpact.gif` | 陨石天降撞击（拖尾陨石 + 爆燃冲击波 + 碎屑余烬） |
| 08 | `08_FX_U6_PoisonVortex.gif` | 剧毒旋涡（双层扭曲毒柱 + 涡旋孢子 + 地面腐雾） |

---

## 二、进 Unity 6 交互式体验（`VFXShowcaseGallery.unity`）

1. 使用 **Unity `6000.3.24f1`** 打开本地工程目录 `vfx-lab-u6/`；
2. 打开 Build Settings 0 号主场景：`Assets/VFXCore/Gallery/VFXShowcaseGallery.unity`；
3. 点击顶部 **Play** 按钮进入 3D 交互展厅。

### 展厅快捷键与交互操作

| 操作 / 快捷键 | 功能 |
| :--- | :--- |
| **点击展台** 或按 **`1` ~ `4`** | 镜头平滑聚焦到当前页对应展台 |
| **鼠标左键拖拽** | 360° 环绕旋转观察特效各角度细节 |
| **鼠标滚轮** | 推近 / 拉远焦距缩放 |
| **`←` / `→`** | 翻页切换 Batch 1 / Batch 2 展厅 |
| **底部元素按钮** | 一键实时切换 **6 元素 LUT**（Fire / Ice / Lightning / Poison / Holy / Shadow） |
| **底部倍速按钮** | 一键切换 **`0.25x` / `0.5x` / `1x`** 慢放审阅爆发与溶解细节 |
| **`ESC`** | 返回展厅总览视角 |
| **`H`** | 隐藏 / 显示 HUD 界面（纯净截屏/录屏模式） |

---

## 三、跨项目稳定工作流结构与一键命令

本仓库仅对纯源码、Shader、工具脚本与工程规范进行版本管理，跨项目可直接复用：

### 目录与模块总览

| 路径 | 定位与核心资产 |
| :--- | :--- |
| `packages/com.local.vfx-core/` | **Unity 6 本地 UPM 核心包**：4 套 URP 17 Shader（`VFX_Uber_FlowDissolve`、`VFX_Mesh_FresnelShield`、`VFX_Ribbon_Trail`、`VFX_Distortion_HeatHaze` + `VFXCommon.hlsl`）+ 8 标准 UNorm8 3D VFX Mesh 生成器 + Unity 6 `VfxParamTool` 参数化导入导出工具 + `VFXShowcaseGallery` 交互画廊 Runtime（详见 [`packages/com.local.vfx-core/README.md`](packages/com.local.vfx-core/README.md)） |
| `tools/texgen/` | **确定性程序化贴图与 6 元素 LUT 生成器**：纯 Python（`numpy` + `Pillow`），同 `--seed` 字节级复现，输出 512×512 严格周期无缝噪声、四边归零粒子遮罩与 256×4 六元素 LUT（详见 [`tools/texgen/README.md`](tools/texgen/README.md)） |
| `tools/gifgen/` | **暗底抗色带 Oklab GIF 与多宫格合成器**：零外部二进制依赖，解决暗底泛绿/色带/闪烁与体积膨胀，支持 `single`、`grid`（2×2 / 4×2）与 `contact-sheet`（详见 [`tools/gifgen/README.md`](tools/gifgen/README.md)） |
| `docs/VFX_PIPELINE_U6.md` | **Unity 6 无序列帧 VFX 管线总规范**（URP 17 渲染基线、Custom Vertex Streams 协议、命名与目录约束、QA 门禁） |
| `docs/RECIPES_BATCH1.md` | **Batch 1 四套特效蓝图**（Fireball / IceSpikeBurst / ArcSlash / EnergyShield） |
| `docs/RECIPES_BATCH2.md` | **Batch 2 四套特效蓝图**（LightningStrike / MagicCircleAura / MeteorImpact / PoisonVortex） |
| `F:\workwork\tools\Comfy-Desktop` | **跨项目公用 ComfyUI 路径**（用于按需 AI 生成单张核心无缝贴图；启用与接入说明见该目录下 `README_SHARED_TOOL.md`） |

### 常用一键命令

#### 1. 在任意 Unity 6 工程中引入本地 UPM 包

在目标工程 `Packages/manifest.json` 的 `dependencies` 中加入：

```json
"com.local.vfx-core": "file:../packages/com.local.vfx-core"
```

#### 2. 确定性生成程序化贴图库 + 6 元素 LUT 并跑 QA 校验

```bash
python tools/texgen/generate_vfx_textures.py --out _asset_inbox/proc-textures --size 512 --seed 42 --verify
```

#### 3. 合成暗底高清 GIF / 多宫格展示图 & 运行自检

```bash
# 运行 tools/gifgen 端到端自检（含 Oklab 抗色带 A/B 基准测试）
python tools/gifgen/self_test.py

# 单特效 20fps 循环 GIF
python tools/gifgen/gif_composer.py single --frames-dir <frames_dir> --out <out.gif> --fps 20 --size 512 --crossfade-frames 4 --max-mb 6.0

# 多特效同步多宫格 GIF（2x2 或 4x2）
python tools/gifgen/gif_composer.py grid --inputs "A=<dir1>" "B=<dir2>" "C=<dir3>" "D=<dir4>" --cols 2 --cell-size 360 --fps 20 --out <grid.gif>
```

---

## 四、本地工作区约定（资产与代码严格分离）

以下本地目录已配置在 `.gitignore` 中，不提交至 git 仓库，确保仓内 **零 EULA 素材、零二进制贴图大包、零平台临时文件**：

| 目录 | 用途 | 版本控制 |
| :--- | :--- | :--- |
| `vfx-lab-u6/` | Unity 6 主开发与验证沙盒工程（含画廊场景、Prefabs 与 `Reports/showcase_gifs/` 预览成品） | 忽略 |
| `_asset_inbox/` | 原始素材收件箱（程序化输出、CC0 素材包、AI 生成单张贴图） | 忽略 |
| `.ffpane/tasks/`、`.ffpane/threads/`、`.workbench/` 等 | 本地协作与运行临时目录 | 忽略 |
