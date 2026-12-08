# VFX-Forge v2.0.1 MCP Server & Unified CLI Guide

VFX-Forge v2.0 是一个 **零 Unity 工程依赖、零外部重依赖** 的跨引擎实时游戏特效纯产出平台。
任何外部工具（Claude Desktop / Cursor / Antigravity (AGY) / Codex / VS Code / CI/CD 脚本 / 任意游戏工程）均可通过 **标准 MCP `stdio` 服务器** 或 **统一 CLI** 1 秒接入，直接拼装 64 参数配方并导出 **6 种工业级多版本/多引擎交付形态**。

---

## 一、外置资产库路径解析规则（`VFX_FORGE_ASSET_ROOT`）

代码仓与大型外置特效资产库彻底解耦，路径按以下优先级解析（高优先级覆盖低优先级）：
1. CLI `--asset-root <path>` / MCP 工具参数 `assetRoot` / 运行时 `vfx_set_asset_root`
2. 环境变量 `VFX_FORGE_ASSET_ROOT`
3. 仓库根目录 `vfx_forge.config.json` 中的 `"assetRoot"`
4. 默认回退路径：`F:\workwork\tools\vfx-forge-assets`

---

## 二、标准 MCP `stdio` 服务器（`vfx_forge.mcp_server`）

### 1. 启动方式
```bash
# 直接通过标准 Python 模块启动（零第三方依赖）
python -m vfx_forge.mcp_server

# 或 pip install -e . 后使用全局命令
vfx-forge-mcp
```
- **协议版本**：`2024-11-05`（JSON-RPC 2.0）
- **双帧格式自动兼容**：同时原生兼容 `Content-Length` 帧头与换行分隔 `NDJSON`；严格禁止向 `stdout` 输出任何非协议日志（所有诊断日志仅写 `stderr`）。
- **开箱即用客户端配置模板**：直接复制 [configs/mcp_clients.json](../configs/mcp_clients.json) 中的对应片段至 Claude Desktop / Cursor / Antigravity / Codex / VS Code。

### 2. 完整暴露的 10 个 MCP Tools

| # | Tool 名称 | 用途 | 核心参数 |
|---|---|---|---|
| 1 | `vfx_health_check` | 检查代码仓、外置 `VFX_FORGE_ASSET_ROOT`、Python/Pillow/Blender 与三管线 Shader 状态 | `assetRoot?` |
| 2 | `vfx_set_asset_root` | 查看或动态切换外置资产库路径（支持 `persist: true` 写回 `vfx_forge.config.json`） | `path?`, `persist?` |
| 3 | `vfx_list_catalog` | 按谱系/画风过滤列出 6/6 内置模板、14 套风格（含 4 套 `OceanSurvival` 海上生存风格）、5 档画质（含每谱系粒子/Overdraw 预算）、红线与压测基准 | `archetype?`, `styleFamily?`, `includeParameters?` |
| 4 | `vfx_describe_parameters` | 按 8 大域或关键字检索全部 **64 项自描述参数**（ID、范围、默认值、单位与枚举） | `category?`, `query?` |
| 5 | `vfx_search_assets` | 检索外置库（`AssetPool` / `ThirdParty_MIT` / `OpenSourceVFXLibrary`）并标注商用/学习隔离态 | `archetype?`, `carrier?`, `license?`, `keyword?`, `source?`, `commercialOnly?` |
| 6 | `vfx_compose_recipe` | 由高级意图拼装并校验完整 v2.0 声明式配方 JSON（自动维护 Layer 3 同族与 Layer 4 1.15x 空间锁） | `recipeId`, `archetype?`, `stylePreset?`, `qualityPreset?`, `parameterOverrides?`, `surfaceAnchor?`, `savePath?` |
| 7 | `vfx_validate_recipe` | `<1ms` 离线校验任意配方对象或文件路径（64 参数 + L3 + L4 + L7 + 商用隔离） | `recipe?` / `recipePath?` |
| 8 | `vfx_export_package` | 纯 Python 零 Unity 导出全部 **6 种交付形态**（含 SHA256 清单与 0 B 档渗漏审计） | `recipes`, `exportFormat`, `outDir`, `unityTarget?`, `qualityPreset?`, `styles?`, `qualities?` |
| 9 | `vfx_generate_integration_code` | 为任意配方生成开箱即用且通过 Roslyn 实编验真的 `unity_csharp`（支持 `raycast`/`play`/`projectile`/`attached`/`all`）、`godot_gdscript`、`unreal_json` 或 `cli_command` | `recipeId`, `target`, `parameterOverrides?`, `surfaceMode?` |
| 10 | `vfx_ingest_asset` | 向外置资产库入库校验新 CC0/MIT 资产（商用硬拦截 + Flipbook 质心测量 + Mesh/Texture/VDB 验真） | `assetType`, `inputPath`, `assetName`, `spdxLicense`, `archetypes`, `dryRun?` |

### 3. 完整暴露的 5 个 MCP Resources
- `vfxforge://catalog` — 全谱系离线能力目录 JSON
- `vfxforge://parameters` — 8 大域 64 项参数权威元数据表
- `vfxforge://schemas/recipe` — Draft 2020-12 配方 Schema (v2.0.0)
- `vfxforge://schemas/style` — Layer 3 有界同画风族风格 Schema (v2.0.0)
- `vfxforge://guides/quickstart` — 4 步 AI/CLI 接入速查手册

---

## 三、统一 CLI 命令参考（`vfx-forge` / `python -m vfx_forge.cli` / `Tools/vfx_forge_cli.py`）

所有子命令均支持全局 `--asset-root <dir>` 与 `--json`（机器可读 JSON 输出）：

```powershell
# 1. 环境与外置资产库健康检查
python -m vfx_forge.cli health --json

# 2. 查看或切换外置资产库
python -m vfx_forge.cli config --json
python -m vfx_forge.cli config --set-asset-root "F:\workwork\tools\vfx-forge-assets" --persist

# 3. 查看或离线刷新 v2.0.0 Schemas 与全谱系目录（零 Unity）
python -m vfx_forge.cli catalog --refresh --json
python -m vfx_forge.cli catalog --archetype Burst_Impact

# 4. 检索 8 大域 64 项暴露参数
python -m vfx_forge.cli params --category Shader --json
python -m vfx_forge.cli params --query fresnel

# 5. 检索外置商用资产库
python -m vfx_forge.cli search-assets --archetype Burst_Impact --commercial-only --json

# 6. 高级意图拼装并落盘 v2.0 配方
python -m vfx_forge.cli compose --recipe-id boss_void_slam --archetype Burst_Impact `
  --style DarkARPG_ShadowVoid --quality PC_Ultra `
  --params '{"aoeRadiusMeters":3.2,"emissionGain":1.8,"hitStopMs":60}' `
  --out Dist/boss_void_slam.json --json

# 7. <1ms 离线校验配方（合法返回 0，违规返回 1 并附行号与规则码）
python -m vfx_forge.cli validate --recipe Examples/Recipes/ai_demo_void_nova_burst.json

# 8. 6 种纯 Python 导出形态（零 Unity）
# 8a) Unity 6 URP 17 UPM 包
python -m vfx_forge.cli export --recipes burst_hellfire,slash_crimson_heavy --format unity6_urp17_upm --quality PC_Ultra --out Dist/demo_u6_upm
# 8b) Unity 2022.3 LTS URP 14 UPM 包
python -m vfx_forge.cli export --recipes burst_hellfire --format unity2022_urp14_upm --quality Console_High --out Dist/demo_u2022_upm
# 8c) Unity Built-in RP 兼容包
python -m vfx_forge.cli export --recipes burst_hellfire --format unity_builtin_pack --quality Mobile_Mid --out Dist/demo_builtin
# 8d) 纯 Python 标准 tar.gz .unitypackage（含确定性 GUID 与线性/sRGB 规范 .meta）
python -m vfx_forge.cli export --recipes all --format unitypackage --unity-target unity6_urp17 --quality Mobile_Mid --out Dist/demo_unitypackage
# 8e) 跨引擎通用包（Godot 4 / Unreal 5 / Cocos / Three.js）
python -m vfx_forge.cli export --recipes all --format universal_bundle --quality Mobile_Mid --out Dist/demo_universal
# 8f) 多风格 × 多画质批量变体矩阵（默认 5 风格 × 3 画质 = 15 套变体 + 预算对比表）
python -m vfx_forge.cli export --recipes burst_hellfire --format preset_matrix --out Dist/demo_matrix

# 9. 一键生成多引擎业务接入代码（支持 raycast / play / projectile / attached / all 模式）
python -m vfx_forge.cli codegen --recipe burst_hellfire --target unity_csharp --surface-mode raycast
python -m vfx_forge.cli codegen --recipe projectile_storm_bolt --target unity_csharp --surface-mode projectile
python -m vfx_forge.cli codegen --recipe ocean_loot_pickup_glint --target unity_csharp --surface-mode attached
python -m vfx_forge.cli codegen --recipe slash_crimson_heavy --target godot_gdscript
python -m vfx_forge.cli codegen --recipe burst_hellfire --target unreal_json

# 10. 商用合规资产入库预检（支持 --dry-run）
python -m vfx_forge.cli ingest --type texture --input path/to/tex.png --name my_cc0_mask --license CC0-1.0 --archetypes Burst_Impact --dry-run --json

# 11. 启动 MCP stdio 服务器
python -m vfx_forge.cli mcp
```

---

## 四、5 档画质预设：每类谱系粒子上限与 Overdraw 参考值（`archetypeBudgets`）

全部 5 档跨平台画质预设（`PC_Ultra` / `Console_High` / `Mobile_Mid` / `Mobile_Low` / `WebGL_Lite`）均已在 `vfx_forge/presets.py` 与 `Schemas/vfx_catalog_index.json` 中内嵌结构化 `archetypeBudgets`（含 `maxParticles`、`maxTris`、`maxBatches`、`maxOverdrawLayers`、`maxVramMB`、`recommendedTextureSize`）。以下重点列出主力档位 **`Console_High`** 与 **`Mobile_Mid`** 的每谱系工程预算参考值：

| 特效谱系 | `Console_High` 粒子上限 | `Console_High` Overdraw 上限 | `Console_High` Tris / Batches / VRAM | `Mobile_Mid` 粒子上限 | `Mobile_Mid` Overdraw 上限 | `Mobile_Mid` Tris / Batches / VRAM |
|---|---:|---:|---|---:|---:|---|
| `Burst_Impact` | **140** | **3.5x** | 2200 / 7 / 18 MB (1024px) | **85** | **2.5x** | 1500 / 6 / 12 MB (1024px) |
| `Slash_Trail` | **85** | **2.6x** | 720 / 6 / 10 MB (1024px) | **55** | **2.0x** | 520 / 5 / 8 MB (1024px) |
| `Projectile_Beam` | **95** | **2.8x** | 720 / 6 / 10 MB (1024px) | **60** | **2.2x** | 520 / 5 / 8 MB (1024px) |
| `Zone_Shield_Aura` | **105** | **3.0x** | 750 / 6 / 14 MB (1024px) | **65** | **2.3x** | 550 / 5 / 9 MB (1024px) |
| `Continuous_Fluid_Env` | **130** | **3.4x** | 2100 / 7 / 18 MB (1024px) | **80** | **2.6x** | 1450 / 6 / 11 MB (1024px) |
| `Status_Interaction` | **90** | **2.5x** | 720 / 6 / 12 MB (1024px) | **55** | **2.0x** | 520 / 5 / 8 MB (1024px) |

> `PC_Ultra`（最高 180 粒子 / 4.0x Overdraw / 2048px）、`Mobile_Low`（最高 48 粒子 / 2.0x Overdraw / 512px）与 `WebGL_Lite`（最高 40 粒子 / 1.8x Overdraw / 512px）的完整逐谱系数据可通过 `vfx_list_catalog` 或 `python -m vfx_forge.cli catalog --json` 直接读取。

---

## 五、海上生存项目接入示例：如何用 `vfx_ingest_asset` 导入自定义水花/木屑贴图并套用海上风格

面向「海上末世生存、低模写实偏风格化（非暗黑地狱火）」项目，VFX-Forge v2.0.1 新增专属画风家族 **`OceanSurvival`**（同族兼容别名 `Stylized_Ocean`）与 **4 套实战风格预设**：
- `OceanSurvival_SeaSprayFoam` — 清透深海青/碧蓝水花 + 洁白蓬松海沫（高明度低饱和写实水雾，绝不荧光刺眼），适用落水/浪花拍击/水花爆发；
- `OceanSurvival_WoodDebrisImpact` — 暖褐漂流木/船板碎屑 + 干爽灰褐木尘，适用砍伐/木筏受击/船体破坏；
- `OceanSurvival_StoneChipImpact` — 海礁冷灰岩屑 + 柔和海滩沙砾粉尘，适用采矿/礁石撞击；
- `OceanSurvival_LootPickupGlint` — 清新海风珍珠白 + 柔和日光淡金拾取闪光与轻盈提示光柱，适用海上飘浮物资拾取与交互高亮。

并随仓附带 2 份开箱可用的示例配方：[Examples/Recipes/ocean_sea_spray_impact.json](../Examples/Recipes/ocean_sea_spray_impact.json) 与 [Examples/Recipes/ocean_loot_pickup_glint.json](../Examples/Recipes/ocean_loot_pickup_glint.json)。

### 1. 用 CLI 入库自定义水花/木屑贴图并导出 Unity 6 URP 17 UPM 包
```powershell
# Step 1：先 dry-run 校验商用许可（CC0/MIT/Unlicense）与贴图通道/分辨率
python -m vfx_forge.cli ingest --type texture `
  --input "D:\MyOceanGame\Art\VFX\custom_sea_foam_splash_1k.png" `
  --name ocean_custom_foam_splash `
  --license CC0-1.0 `
  --archetypes Burst_Impact,Continuous_Fluid_Env `
  --dry-run --json

# Step 2：确认通过后去掉 --dry-run，正式入库到外部 VFX_FORGE_ASSET_ROOT/AssetPool/04_Textures/
python -m vfx_forge.cli ingest --type texture `
  --input "D:\MyOceanGame\Art\VFX\custom_wood_splinter_512.png" `
  --name ocean_custom_wood_splinter `
  --license CC0-1.0 `
  --archetypes Burst_Impact --json

# Step 3：拼装「木筏受击碎屑」配方并套用 OceanSurvival_WoodDebrisImpact 风格 + Console_High 预算
python -m vfx_forge.cli compose `
  --recipe-id ocean_raft_wood_hit `
  --archetype Burst_Impact `
  --style OceanSurvival_WoodDebrisImpact `
  --quality Console_High `
  --surface-anchor ImpactNormalBurst `
  --params '{"aoeRadiusMeters":1.6,"surfaceKind":"Wood","enableDynamicLight":false}' `
  --out Dist/ocean_raft_wood_hit.json --json

# Step 4：导出为 Unity 6 URP 17 独立 UPM 包（含完整 PoolAssets/ 共享闭包、Recipes/ 与全量 .meta）
python -m vfx_forge.cli export `
  --recipes Examples/Recipes/ocean_sea_spray_impact.json,Examples/Recipes/ocean_loot_pickup_glint.json,Dist/ocean_raft_wood_hit.json `
  --format unity6_urp17_upm `
  --quality Console_High `
  --out Dist/com.vfxforge.ocean_pack --json
```

### 2. 用 MCP 工具完成同等入库、拼装与 UPM 导出（AI Agent 一键调用）
```json
// (1) 入库自定义水花贴图（先 dryRun: true 预检，确认后改 false 写入外置资产库）
{
  "tool": "vfx_ingest_asset",
  "arguments": {
    "assetType": "texture",
    "inputPath": "D:\\MyOceanGame\\Art\\VFX\\custom_sea_foam_splash_1k.png",
    "assetName": "ocean_custom_foam_splash",
    "spdxLicense": "CC0-1.0",
    "archetypes": ["Burst_Impact", "Continuous_Fluid_Env"],
    "dryRun": false
  }
}

// (2) 拼装海礁采矿石屑配方
{
  "tool": "vfx_compose_recipe",
  "arguments": {
    "recipeId": "ocean_reef_stone_chip",
    "archetype": "Burst_Impact",
    "stylePreset": "OceanSurvival_StoneChipImpact",
    "qualityPreset": "Mobile_Mid",
    "surfaceAnchor": "ImpactNormalBurst",
    "parameterOverrides": {
      "aoeRadiusMeters": 1.4,
      "surfaceKind": "Stone",
      "enableDynamicLight": false
    },
    "savePath": "Dist/ocean_reef_stone_chip.json"
  }
}

// (3) 导出 Unity 6 URP 17 UPM 包（PoolAssets/ 与 Recipes/ 位于包内立即可见路径，零缺失依赖）
{
  "tool": "vfx_export_package",
  "arguments": {
    "recipes": [
      "Examples/Recipes/ocean_sea_spray_impact.json",
      "Examples/Recipes/ocean_loot_pickup_glint.json",
      "Dist/ocean_reef_stone_chip.json"
    ],
    "exportFormat": "unity6_urp17_upm",
    "qualityPreset": "Console_High",
    "outDir": "Dist/com.vfxforge.ocean_pack"
  }
}
```
> 导出的 UPM 包（`Dist/com.vfxforge.ocean_pack/`）已直接包含 `PoolAssets/`（完整含 `flare_01.png`、`spark_01.png`、`spark_05.png`、`vfx_noise_domain_warp_1k.png` 等编译器共享核心资产）、`Recipes/` 以及全部文件与目录的规范 `.meta`，通过 Unity Package Manager `Add package from disk...` 导入后无需再手动导入 Samples 即可直接物化使用。
