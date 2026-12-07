# VFX-Forge v2.0 MCP Server & Unified CLI Guide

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
| 3 | `vfx_list_catalog` | 按谱系/画风过滤列出 6/6 内置模板、10 套风格、5 档画质、红线与压测基准 | `archetype?`, `styleFamily?`, `includeParameters?` |
| 4 | `vfx_describe_parameters` | 按 8 大域或关键字检索全部 **64 项自描述参数**（ID、范围、默认值、单位与枚举） | `category?`, `query?` |
| 5 | `vfx_search_assets` | 检索外置库（`AssetPool` / `ThirdParty_MIT` / `OpenSourceVFXLibrary`）并标注商用/学习隔离态 | `archetype?`, `carrier?`, `license?`, `keyword?`, `source?`, `commercialOnly?` |
| 6 | `vfx_compose_recipe` | 由高级意图拼装并校验完整 v2.0 声明式配方 JSON（自动维护 Layer 3 同族与 Layer 4 1.15x 空间锁） | `recipeId`, `archetype?`, `stylePreset?`, `qualityPreset?`, `parameterOverrides?`, `surfaceAnchor?`, `savePath?` |
| 7 | `vfx_validate_recipe` | `<1ms` 离线校验任意配方对象或文件路径（64 参数 + L3 + L4 + L7 + 商用隔离） | `recipe?` / `recipePath?` |
| 8 | `vfx_export_package` | 纯 Python 零 Unity 导出全部 **6 种交付形态**（含 SHA256 清单与 0 B 档渗漏审计） | `recipes`, `exportFormat`, `outDir`, `unityTarget?`, `qualityPreset?`, `styles?`, `qualities?` |
| 9 | `vfx_generate_integration_code` | 为任意配方生成开箱即用的 `unity_csharp`（含 `RaycastHit` 贴地/墙/斜坡）、`godot_gdscript`、`unreal_json` 或 `cli_command` | `recipeId`, `target`, `parameterOverrides?` |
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

# 9. 一键生成多引擎业务接入代码
python -m vfx_forge.cli codegen --recipe burst_hellfire --target unity_csharp
python -m vfx_forge.cli codegen --recipe burst_hellfire --target godot_gdscript
python -m vfx_forge.cli codegen --recipe burst_hellfire --target unreal_json

# 10. 商用合规资产入库预检（支持 --dry-run）
python -m vfx_forge.cli ingest --type texture --input path/to/tex.png --name my_cc0_mask --license CC0-1.0 --archetypes Burst_Impact --dry-run --json

# 11. 启动 MCP stdio 服务器
python -m vfx_forge.cli mcp
```
