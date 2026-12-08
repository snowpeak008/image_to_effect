# VFX-Forge v2.0.1 外部 AI 编程助手接入说明书

本文档面向通过 **MCP（Model Context Protocol）** 或 **CLI** 接入 `vfx-forge` v2.0.1 的外部 AI 编程助手（Claude Desktop / Cursor / Antigravity (AGY) / Codex / VS Code Copilot / Cline）及自动化 CI/CD 管线。

v2.0.0 彻底解耦了 Unity 编辑器依赖：**AI 无需本地安装或启动 Unity**，即可完成 **发现目录 → 检索资产 → 拼装 64 参数配方 → 亚毫秒校验 → 多引擎导出（含纯 Python `.unitypackage` / UPM / Godot / Unreal / Three.js / 15 变体矩阵）→ 生成业务集成代码** 全链路闭环！

---

## 一、1 秒接入 MCP 服务器

直接将 [configs/mcp_clients.json](../configs/mcp_clients.json) 中的配置复制到你的 AI 客户端（示例为通用 `mcpServers`）：

```json
{
  "mcpServers": {
    "vfx-forge": {
      "command": "python",
      "args": ["-m", "vfx_forge.mcp_server"],
      "cwd": "D:\\WorkWork\\Assist\\image_to_smart",
      "env": {
        "PYTHONPATH": "D:\\WorkWork\\Assist\\image_to_smart",
        "VFX_FORGE_ASSET_ROOT": "F:\\workwork\\tools\\vfx-forge-assets"
      }
    }
  }
}
```

服务器基于纯 Python 标准库实现标准 JSON-RPC 2.0 MCP（`2024-11-05`），自动兼容 `Content-Length` 帧头与 `NDJSON` 两种传输协议。

---

## 二、标准 4 步 AI 生产工作流

### Step 1：自检与能力发现（零猜测）
- 调用 `vfx_health_check` 确认代码仓与外置 `VFX_FORGE_ASSET_ROOT` 健康连通；
- 读取资源 `vfxforge://catalog` 或调用 `vfx_list_catalog` 获取 **6/6 谱系基础模板**、**14 套有界风格预设**（覆盖 5 大画风族，含 `OceanSurvival` 海上生存 4 套预设）与 **5 档跨平台质量预设**（`PC_Ultra` / `Console_High` / `Mobile_Mid` / `Mobile_Low` / `WebGL_Lite`，每档均附全 6 谱系粒子上限与 Overdraw 参考表 `archetypeBudgets`）；
- 读取资源 `vfxforge://parameters` 或调用 `vfx_describe_parameters` 获取 **8 大域 64 项自描述参数**的精确 ID、类型、范围、默认值与枚举值。

### Step 2：检索外置商用资产库
- 调用 `vfx_search_assets(archetype="Burst_Impact", commercialOnly=True)` 检索外置 `AssetPool` 与 `ThirdParty_MIT` 中的 CC0/MIT/Unlicense 商用安全资产；
- `OpenSourceVFXLibrary` 中的 Tier-B 学习参考库会被显式标记 `commercialSafe: false`，并在校验与导出层硬拦截。

### Step 3：拼装并亚毫秒校验配方
- 调用 `vfx_compose_recipe`：
  ```json
  {
    "recipeId": "boss_void_nova",
    "archetype": "Burst_Impact",
    "stylePreset": "DarkARPG_ShadowVoid",
    "qualityPreset": "Mobile_Mid",
    "surfaceAnchor": "ImpactNormalBurst",
    "parameterOverrides": {
      "aoeRadiusMeters": 3.0,
      "emissionGain": 1.65,
      "fresnelPower": 2.8,
      "hitStopMs": 50
    },
    "savePath": "Dist/boss_void_nova.json"
  }
  ```
- 调用 `vfx_validate_recipe`（`<1ms` 离线执行）验证四条铁律：
  1. **Layer 3 同画风族边界**（`L4_STYLE_FAMILY_MISMATCH` / `L4_MODULE_STYLE_CONFLICT`）；
  2. **Layer 4 地表 Decal 空间锁**（`Burst_Impact`/`Zone_Shield_Aura` 强制 `1.00x ~ 1.30x`）；
  3. **64 项参数范围与类型安全**（同时兼容短 ID 如 `uniformScale`、v2 域前缀如 `shader.fresnelPower` 与 v1 别名如 `visual.erosionSharpness`）；
  4. **Layer 7 预算红线与 0 B 档渗漏**（Burst/Fluid `<=2500` Tris、Compact `<=800` Tris、Particles `<=180`、Batches `<=8`、VRAM `<=24 MB`）。

### Step 4：纯 Python 多引擎导出与业务代码生成
- 调用 `vfx_export_package` 一键产出 6 种交付形态之一：
  - `unity6_urp17_upm`（Unity 6000.x URP 17 独立 UPM 包，内置立即可见 `PoolAssets/` 完整编译器闭包、`Recipes/` 及全量 `.meta`）
  - `unity2022_urp14_upm`（Unity 2022.3 LTS URP 14 独立 UPM 包，同上）
  - `unity_builtin_pack`（Unity Built-in RP 兼容包，同上）
  - `unitypackage`（纯 Python `tar.gz` 标准 `.unitypackage`，含确定性 32 位 GUID 及 Linear/sRGB 规范 `.meta`）
  - `universal_bundle`（Godot 4 + Unreal 5 + Three.js 跨引擎通用包）
  - `preset_matrix`（多风格 × 多画质批量变体矩阵 + 预算对比表）
- 调用 `vfx_generate_integration_code` 生成对应目标引擎的直接可运行代码（`unity_csharp` 与 `VfxForge.cs` / `VfxParameterBlock.cs` / `VfxHandle.cs` 签名 100% 对齐并通过 Roslyn 实编门禁，支持 `raycast` / `play` / `projectile` / `attached` / `all` 模式，以及 `godot_gdscript`、`unreal_json` 或 `cli_command`）。

---

## 三、权威 JSON Schema 文件（`Schemas/` v2.0.0）
- [Schemas/vfx_parameters.schema.json](../Schemas/vfx_parameters.schema.json) — 8 大域 64 项参数元数据注册表
- [Schemas/vfx_recipe.schema.json](../Schemas/vfx_recipe.schema.json) — 声明式 VFX 配方 Schema (Draft 2020-12)
- [Schemas/vfx_style_profile.schema.json](../Schemas/vfx_style_profile.schema.json) — Layer 3 有界同族风格 Schema
- [Schemas/vfx_catalog_index.schema.json](../Schemas/vfx_catalog_index.schema.json) & [Schemas/vfx_catalog_index.json](../Schemas/vfx_catalog_index.json) — 离线生成的全谱系目录索引

更多命令与参数详情见 [docs/MCP_AND_CLI_GUIDE.md](./MCP_AND_CLI_GUIDE.md)。
