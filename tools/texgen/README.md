# `tools/texgen` — Unity 6 无序列帧 VFX 程序化贴图与多元素 LUT 生成器

离线、确定性（固定 `--seed` 字节级复现）、数学严格周期无缝的 Python VFX 贴图生成工具。全部产出 100% 原创 CC0，面向 Unity 6 URP 无序列帧 VFX 管线（粒子 + 3D 模型 + UV 流动 / 溶解 / 畸变 / LUT 换元素）。

## 一、环境依赖

- Python 3.10+（实测 Python 3.12.4）
- `numpy`、`Pillow`（无需 ComfyUI 或 Unity 环境）

## 二、命令行用法

在仓库根目录执行：

```bash
# 生成默认 512x512 贴图库与 256x4 LUT，并自动执行质量校验与输出检验图
python tools/texgen/generate_vfx_textures.py \
  --out _asset_inbox/proc-textures \
  --size 512 \
  --seed 42 \
  --verify
```

### 参数说明

| 参数 | 默认值 | 说明 |
| --- | --- | --- |
| `--out` | `_asset_inbox/proc-textures` | 输出根目录，自动创建 `seamless/`、`masks/`、`luts/`、`verify/` |
| `--size` | `512` | 贴图分辨率（必须为 `>= 64` 的 2 的幂，如 `256`、`512`、`1024`） |
| `--seed` | `42` | 确定性随机种子（基于 `PCG64`，同参数运行产物 SHA-256 100% 一致） |
| `--verify` | `False` | 开启自动化 QA 校验，生成 2×2 无缝检验图、溶解多阈值预览图、LUT 放大预览图、总览联系表 `overview_sheet.png` 与 `verify/verification_metrics.json`；任一指标未通过返回非零退出码 |

## 三、模块结构

- `tools/texgen/generate_vfx_textures.py`：CLI 主入口，调度资产生成与自动化 QA。
- `tools/texgen/noise_lib.py`：核心数学库：
  - 环面坐标 `u = i/W, v = j/H` + 整数周期 Perlin / Ridged / Billow FBM；
  - 双级周期 Domain-Warped 火焰流纹；
  - 环面 Worley/Voronoi `F1` 与 `F2-F1` 细胞/冰裂算法；
  - 各向异性纵向拉伸拖尾条纹；
  - 无散度周期势场中心差分 Curl 涡旋 + 零均值切线空间 RG 畸变法线；
  - Rank 直方图均匀化溶解遮罩（严格线性响应 `0→1` 阈值）；
  - 严控四边归零的径向/环状/拖尾粒子遮罩；
  - 6 元素 `256×4` 色彩 LUT 插值器。
- `tools/texgen/verify_sheets.py`：自动化 QA 校验与英文标注检验图/联系表渲染器。

## 四、贴图资产与 Unity 6 Shader 槽位映射

### 1. 无缝流动噪声与扭曲图（`seamless/`，512×512，Unity `WrapMode = Repeat`）

| 文件名 | 格式 | Unity 导入建议 | 对应 Unity 6 Shader 与槽位 |
| --- | --- | --- | --- |
| `noise_fbm_cloud.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` → `_FlowNoiseTex` / 烟雾云团基础流动槽 |
| `noise_warped_flame.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` → `_MainNoiseTex`（火焰罩/火球尾锥纵向 UV 滚动） |
| `noise_voronoi_cells.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` / 能量护盾 → `_CellNoiseTex`（护盾/岩浆/能量核） |
| `noise_voronoi_cracks.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | 冰刺/雷电裂痕 Shader → `_CrackMaskTex` / `_EmissionNoiseTex` |
| `noise_streak_vertical.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Ribbon_Trail` → `_StreakNoiseTex`（高速拖尾/射线流纹） |
| `noise_curl_turbulence.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` → `_DistortNoiseTex`（火焰/毒雾涡旋扰动 UV） |
| `distort_rg_turbulence.png` | 8-bit RGB | `TextureType = Normal map` 或 `Default (sRGB = OFF)`, `Repeat` | `VFX_Distortion_HeatHaze` → `_DistortNormalMap`（直接 `UnpackNormal` 或 `(RG*2-1)` 驱动屏幕热浪折射，零均值不漂移） |

### 2. 溶解与粒子遮罩图（`masks/`，512×512）

| 文件名 | 格式 | Unity 导入建议 | 对应 Unity 6 Shader 与槽位 |
| --- | --- | --- | --- |
| `dissolve_organic_fire.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` → `_DissolveTex`（有机火焰侵蚀溶解，均匀直方图） |
| `dissolve_crystalline_ice.png` | 8-bit Gray (`L`) | `sRGB = OFF`, `Repeat`, `Bilinear` | `VFX_Uber_FlowDissolve` → `_DissolveTex`（冰晶/晶体多面体锐角溶解） |
| `mask_radial_soft_glow.png` | 8-bit RGBA (`R=G=B=A`) | `sRGB = OFF`, `Clamp`, `Alpha Is Transparency = ON` | 粒子柔光光晕 / 辉光底片 → `_MaskTex`（四边像素严格为 0，无方框边） |
| `mask_radial_sharp_core.png` | 8-bit RGBA (`R=G=B=A`) | `sRGB = OFF`, `Clamp`, `Alpha Is Transparency = ON` | 火花/法球高能核心粒子 → `_MaskTex`（亮核 + 柔光外晕，四边归零） |
| `mask_shockwave_ring.png` | 8-bit RGBA (`R=G=B=A`) | `sRGB = OFF`, `Clamp`, `Alpha Is Transparency = ON` | 冲击波/爆发扩散环 → `_MaskTex`（双边羽化，四边归零） |
| `mask_trail_taper.png` | 8-bit RGBA (`R=G=B=A`) | `sRGB = OFF`, `Clamp`, `Alpha Is Transparency = ON` | `VFX_Ribbon_Trail` → `_MaskTex`（横向与头尾渐隐，X=0 为尾、X≈0.82 为头峰） |

### 3. 256×4 多元素色彩 LUT（`luts/`，256×4 RGB）

统一导入设置：`sRGB = ON`，`WrapMode = Clamp`，`FilterMode = Bilinear`，`Generate Mip Maps = OFF`，`Compression = None`（或 `High Quality`），供 `VFX_Uber_FlowDissolve` 的 `_ColorLutTex`（按 `UV.x = saturate(intensity)` 采样）一键切换 6 种元素视觉风格：

| 文件名 | 色带过渡（`0.0 → 1.0`） | 典型用途 |
| --- | --- | --- |
| `lut_fire.png` | 黑/暗红 → 深红 → 烈橙 → 亮黄 → 炽白核心 | 火焰弹、火墙、爆燃拖尾 |
| `lut_ice.png` | 深渊蓝 → 寒冰蓝 → 亮青 → 霜白 | 冰刺、寒霜光环、冻结溶解 |
| `lut_lightning.png` | 暗紫蓝 → 电光蓝 → 亮青紫 → 纯白电芯 | 雷电链、电弧核心、麻痹爆发 |
| `lut_poison.png` | 暗墨绿 → 毒翠绿 → 荧光黄绿 → 刺眼白绿 | 毒雾、腐蚀酸液、剧毒光柱 |
| `lut_holy.png` | 暗琥珀 → 暖金 → 圣光亮金 → 纯白 | 圣盾、治愈光环、神圣斩击 |
| `lut_shadow.png` | 纯黑 → 深渊紫 → 暗洋红 → 诡异淡紫边 | 暗影箭、虚空裂隙、诅咒溶解 |
