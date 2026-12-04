# `tools/vfxpkg/` — OpenVFX v1.0 打包校验与异形 3D VFX 网格生成工具集

纯 Python 3（仅依赖标准库 + `numpy`，零重型第三方库），配套 [docs/OPENVFX_SPEC_V1.md](../../docs/OPENVFX_SPEC_V1.md) 与 [docs/schemas/vfx_spec.v1.schema.json](../../docs/schemas/vfx_spec.v1.schema.json)。

## 目录内容

| 文件 | 职责 |
| :--- | :--- |
| `__init__.py` | 导出 `STYLE_PROFILES`（4 风格）与 `SHADER_CONTRACTS`（9 契约）注册表常量 |
| `bundle_validator.py` | 校验任意 `.vfxbundle/` 目录是否符合 OpenVFX v1 Schema、注册表与资产内容规范（深检 `.obj`、`.glb`、`.png`） |
| `mesh_sculptor.py` | 确定性生成 6 种现代风格化异形 3D VFX 网格，同步导出 Wavefront `.obj` 与标准二进制 glTF 2.0 `.glb`（含展开 UV、归一化法线、`COLOR_0` 顶点色渐隐） |
| `self_test.py` | 一键端到端自检：生成全部 6 种网格、深检全部 `.obj`/`.glb` 几何与 glTF 2.0 结构，并用 3D/2D 正例与 4 组负例跑通 `bundle_validator.py` |

---

## CLI 用法（在仓库根目录运行）

### 1. 生成全部 6 种现代异形 3D VFX 网格（`.obj` + `.glb`）
```powershell
python tools/vfxpkg/mesh_sculptor.py --out _asset_inbox/vfx-meshes-glb --manifest
```

按需仅生成指定模型：
```powershell
python tools/vfxpkg/mesh_sculptor.py --out _asset_inbox/vfx-meshes-glb --meshes vfx_cel_cloud_sphere vfx_ink_swept_ribbon
```

可选模型名：
- `vfx_cel_cloud_sphere`（3D 卡通膨胀烟火球）
- `vfx_cel_cloud_cluster`（3D 卡通复合爆发云簇）
- `vfx_ink_swept_ribbon`（扭曲挥砍飞白刃带）
- `vfx_spiral_vortex_shell`（螺旋褶皱能量壳）
- `vfx_shattered_rock_chunk`（锐利多面体崩裂碎石块）
- `vfx_polar_shock_disc`（极坐标微拱冲击波盘）

### 2. 校验任意 `.vfxbundle/` 目录
```powershell
python tools/vfxpkg/bundle_validator.py path/to/fx_cel_explosion.vfxbundle
```

输出机器可读 JSON 校验报告或自定义 Schema：
```powershell
python tools/vfxpkg/bundle_validator.py path/to/fx_cel_explosion.vfxbundle `
  --schema docs/schemas/vfx_spec.v1.schema.json `
  --json-out path/to/fx_cel_explosion.vfxbundle/preview/validation_report.json
```

校验项涵盖：
1. `vfx_spec.v1.json` 与 `vfx_spec.v1.schema.json` 全量字段/类型/枚举/正则/范围校验；
2. `styleProfile` / `supportedStyles` / `shaderContract` 注册表核验；
3. 资产 ID 唯一性、材质→贴图、图层→网格/材质跨引用完整性、曲线单调性检查；
4. 路径防穿越与文件存在性校验；
5. `.obj` / `.glb`（glTF 2.0 头部、JSON/BIN 块 4 字节对齐、POSITION min/max、归一化法线、UV、有效索引）与 `.png`（魔数、IHDR、CRC32、IEND）深度二进制校验。

### 3. 运行全套自检（推荐每次修改后执行）
```powershell
python tools/vfxpkg/self_test.py
```

默认将 6 种 `.obj`/`.glb`、`mesh_manifest.json` 与 `verification_summary.json` 输出至 `_asset_inbox/vfx-meshes-glb/`，全部通过返回退出码 `0`。
