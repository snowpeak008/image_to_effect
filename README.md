# VFX-Forge v2.0.1 — 纯产出跨引擎实时游戏特效平台（MCP + 多版本多引擎导出 + 64 参数）

**VFX-Forge v2.0.1** 是一个 **零 `UnityProject/` 重型依赖、代码与大型外置资产彻底解耦** 的商业级实时游戏特效纯产出平台。
它同时面向 **Unity 6 (URP 17) / Unity 2022.3 LTS (URP 14) / Unity Built-in RP / Godot 4 / Unreal Engine 5 / Three.js**，并内置 **标准 JSON-RPC 2.0 MCP `stdio` 服务器** 与 **统一 Python CLI**，让任何外部 AI 助手或游戏工程都能 1 秒接入、按需拼装并导出开箱即用的商业安全 VFX 交付包。

---

## 一、v2.0.1 核心特性一览

| 维度 | 核心能力 | 交付形态 |
|---|---|---|
| **1. 8 大域 64 项自描述参数** | Spatial(12) · Timing(10) · Visual(10) · Shader(10) · Physics(6) · Feedback(6) · Quality/LOD(6) · Gameplay/Audio(4)，C# `VfxParamId` 与 Python/JSON Schema 100% 同步 | `vfx_forge/params_schema.py`、`Schemas/vfx_parameters.schema.json`、`Packages/com.vfxforge.core/` |
| **2. 全谱系预设矩阵** | **6/6** 特效谱系内置模板 × **3** 生命周期 × **4** 渲染载体；**14 套**覆盖 **5 大画风族**（含 `OceanSurvival` 海上生存 4 套风格预设 + 2 份示例配方）的有界风格预设；**5 档**跨平台质量预设（`PC_Ultra` → `WebGL_Lite`），每档内嵌全 6 谱系粒子上限与 Overdraw 参考值 (`archetypeBudgets`) | `vfx_forge/presets.py`、`Schemas/vfx_catalog_index.json`、`Examples/Recipes/` |
| **3. 纯 Python 6 形态导出引擎（零 Unity 依赖）** | `unity6_urp17_upm`、`unity2022_urp14_upm`、`unity_builtin_pack`（内置包内直接可见 `PoolAssets/` 完整编译器闭包、`Recipes/` 及全量文件与目录 `.meta`）、纯 Python 标准 `tar.gz` **`.unitypackage`**（确定性 32-hex GUID + 规范 Linear/sRGB `.meta`）、`universal_bundle`（Godot/Unreal/Three.js）、`preset_matrix`（多风格×多画质批量矩阵） | `vfx_forge/exporter.py` |
| **4. 标准 MCP `stdio` 服务器 & Roslyn 实编验真 Codegen** | 纯 Python 标准库实现 JSON-RPC 2.0 (`2024-11-05`)，双兼容 `Content-Length` 与 `NDJSON`，暴露 **10 MCP Tools + 5 MCP Resources**；`unity_csharp` 生成代码支持 `raycast`/`play`/`projectile`/`attached`/`all` 并接入 Roslyn `csc.dll` 零警告自动化编译测试 | `vfx_forge/mcp_server.py`、`vfx_forge/composer.py`、`configs/mcp_clients.json` |
| **5. 统一生产 CLI & 资产入库门禁** | 11 个子命令（`health` / `config` / `catalog` / `params` / `search-assets` / `compose` / `validate` / `export` / `codegen` / `ingest` / `mcp`），严格执行 **0 Tier-B / 非商用资产渗漏硬检** 与 SHA256 清单验真 | `vfx_forge/cli.py`、`Tools/vfx_forge_cli.py`、`pyproject.toml` |
| **6. 轻量化代码仓 + 外置资产库** | 仓库仅保留核心代码、Schema 与工具；大型 CC0/MIT 种子与烘焙资产外置存放于 `VFX_FORGE_ASSET_ROOT`（默认 `F:\workwork\tools\vfx-forge-assets`），按需收集最小依赖闭包 | `vfx_forge.config.json`、`vfx_forge/config.py` |

---

## 二、仓库目录结构

```text
vfx-forge/
├── README.md                          # v2.0.0 平台总览（本文件）
├── pyproject.toml                     # PEP 621 标准包定义（入口: vfx-forge, vfx-forge-mcp）
├── vfx_forge.config.json              # 外置 VFX_FORGE_ASSET_ROOT 默认配置
├── vfx_forge/                         # 标准 Python 核心包（零外部重依赖）
│   ├── config.py                      # 外置资产路径解析优先级与环境自检
│   ├── params_schema.py               # 8 大域 64 项自描述参数注册表
│   ├── presets.py                     # 6 全谱系模板 + 14 风格预设(含 4 套海上生存) + 5 档画质每谱系预算 + 共享编译器闭包表
│   ├── validator.py                   # <1ms 离线配方校验（64 参数 + L3 + L4 + L7 + 商用隔离）
│   ├── composer.py                    # 高级意图拼装器 + 多引擎业务代码生成器
│   ├── assets.py                      # 外置资产检索 + 商用门禁 + Flipbook 质心测量入库
│   ├── catalog.py                     # 零 Unity 离线 Schema 与目录索引生成器
│   ├── exporter.py                    # 纯 Python 6 形态多版本/多引擎导出引擎
│   ├── mcp_server.py                  # 标准 JSON-RPC 2.0 MCP stdio 服务器 (10 Tools + 5 Resources)
│   └── cli.py                         # 统一 11 子命令生产 CLI
├── Packages/
│   └── com.vfxforge.core/             # 可移植 Unity 核心包（64 参数运行时 + 三管线 Shader + AutoMaterializer）
├── Schemas/                           # v2.0.0 机器可读 JSON Schema 与离线目录索引
│   ├── vfx_parameters.schema.json
│   ├── vfx_recipe.schema.json
│   ├── vfx_style_profile.schema.json
│   ├── vfx_catalog_index.schema.json
│   ├── vfx_catalog_index.json
│   └── benchmarks/stress_18_concurrent_report.json
├── Examples/Recipes/                  # 标准合法示例与违规反例配方
├── Tools/vfx_forge_cli.py             # 向后兼容 CLI 入口（代理至 vfx_forge.cli）
├── configs/mcp_clients.json           # Claude Desktop / Cursor / AGY / Codex / VS Code MCP 配置模板
├── docs/
│   ├── MCP_AND_CLI_GUIDE.md           # MCP 10 工具 + 5 资源与 CLI 完整参考手册
│   ├── AI_AGENT_INTEGRATION.md        # AI Agent 4 步零 Unity 闭环接入指南
│   ├── PROGRAMMER_API_GUIDE.md        # Unity 运行时零 GC API 与 64 参数指南
│   ├── ARCHITECTURE_8LAYER_SPEC.md    # 8 层架构契约规范
│   └── THIRD_PARTY_NOTICES.md         # 商用安全开源许可声明
└── tests/
    └── test_vfx_forge_v2_e2e.py       # 全链路自动化端到端测试套件
```

---

## 三、快速开始（无需 Unity）

```powershell
# 1. 可选：以可编辑模式安装 CLI 与 MCP 命令（也可直接用 python -m）
pip install -e . --no-build-isolation

# 2. 环境与外置资产库连通性检查
python -m vfx_forge.cli health

# 3. 拼装一个 Dark ARPG 暗影虚空爆发配方并离线校验
python -m vfx_forge.cli compose --recipe-id void_nova_v2 --archetype Burst_Impact `
  --style DarkARPG_ShadowVoid --quality Console_High --out Dist/void_nova_v2.json

# 4. 纯 Python 生成标准 .unitypackage（零 Unity，确定性 GUID + 规范 .meta）
python -m vfx_forge.cli export --recipes burst_hellfire,slash_crimson_heavy `
  --format unitypackage --unity-target unity6_urp17 --quality Mobile_Mid --out Dist/sample_unitypackage

# 5. 生成 5 风格 × 3 画质 = 15 套批量变体矩阵
python -m vfx_forge.cli export --recipes burst_hellfire --format preset_matrix --out Dist/sample_matrix

# 6. 启动标准 MCP stdio 服务器
python -m vfx_forge.mcp_server
```

---

## 四、文档索引
- **MCP 与 CLI 完整指南**：[docs/MCP_AND_CLI_GUIDE.md](./docs/MCP_AND_CLI_GUIDE.md)
- **AI 编程助手接入指南**：[docs/AI_AGENT_INTEGRATION.md](./docs/AI_AGENT_INTEGRATION.md)
- **MCP 客户端现成配置**：[configs/mcp_clients.json](./configs/mcp_clients.json)
- **Unity 程序员运行时 API 指南**：[docs/PROGRAMMER_API_GUIDE.md](./docs/PROGRAMMER_API_GUIDE.md)
- **8 层架构规范**：[docs/ARCHITECTURE_8LAYER_SPEC.md](./docs/ARCHITECTURE_8LAYER_SPEC.md)
