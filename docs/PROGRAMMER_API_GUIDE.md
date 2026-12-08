# VFX-Forge Runtime API 程序员接入手册（v2.0.1）

本文档面向游戏玩法程序员、技术美术与 AI 编程助手，提供 `com.vfxforge.core`（**v2.0.1**）多版本通用 Unity 包生产级运行时 API、**无需 VFX Graph 硬依赖的纯 Shuriken 开箱接入**、**8 大域全量 64 项自描述参数目录**、**128-bit 零 GC 稀疏掩码**、**5 档跨平台画质预设 × 6 大谱系粒子/Overdraw 预算参考表**、**三管线 DX11/DX12/Vulkan/Metal 跨 API 着色器（URP 17 / URP 14 / Built-in RP）** 以及 **UPM 原生感知的 `VfxAutoMaterializer` 一键 JSON 物化工作流**。

---

## 1. 多版本 Unity 管线与零 VFX Graph 依赖接入指引

`com.vfxforge.core` v2.0.1 最低兼容 **`unity: "2022.3"`**，彻底移除对 `Unity.VisualEffectGraph.Runtime` 的硬引用，并通过官方 `versionDefines` 实现**可选 VFX Graph 支持**：

- **无需安装 VFX Graph（默认推荐路径）**：未安装 `com.unity.visualeffectgraph` 的工程（如 URP + Shuriken `ParticleSystem` 项目）可直接导入零编译错误、零警告，100% 走高性能 Shuriken `ParticleSystem` + `MaterialPropertyBlock` 渲染路径。
- **可选自动启用 VFX Graph**：当工程安装了 `com.unity.visualeffectgraph >= 14.0.0` 时，`VFXForge.Core.asmdef` 与 `VFXForge.Editor.asmdef` 自动定义 `VFXFORGE_HAS_VFXGRAPH`，`VfxDirectorController` 自动编译并接管子节点 `VisualEffect` 的 `Reinit()` 与确定性 `Simulate()`。
- **DX11 / DX12 / Vulkan / Metal 跨图形 API 兼容**：URP 17 与 URP 14 的双面着色器统一采用 URP 官方跨 API 宏 `FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC` 与 `IS_FRONT_VFACE(facing, 1.0h, -1.0h)`，全部着色器显式声明 `#pragma target 3.5` 并严格初始化输出结构体，在 DX11 SM5.0 下零告警编译。

| 目标 Unity 版本与渲染管线 | 自动识别类型 (`VfxRenderPipelineKind`) | 内置着色器路径 | 默认映射 Shader 名称 |
| :--- | :--- | :--- | :--- |
| **Unity 6000.x + URP 17** | `Unity6_URP17` | `Shaders/` | `VFXForge/URP17/6WayLitMV`<br>`VFXForge/URP17/ArchetypeMeshErosion`<br>`VFXForge/URP17/GroundCraterDecal` |
| **Unity 2022.3 LTS + URP 14** | `Unity2022_URP14` | `Shaders/URP14/` | `VFXForge/URP14/6WayLitMV`<br>`VFXForge/URP14/ArchetypeMeshErosion`<br>`VFXForge/URP14/SurfaceImpactDecal` |
| **Unity Built-in Render Pipeline** | `BuiltIn` | `Shaders/BuiltIn/` | `VFXForge/BuiltIn/6WayLitMV`<br>`VFXForge/BuiltIn/ArchetypeMeshErosion`<br>`VFXForge/BuiltIn/SurfaceImpactDecal` |

> **全管线确定性保证**：全部 9 份着色器均由确定性 `_VfxTime` 驱动（严格零 `_Time` 抖动），并统一支持 `_HueShiftDegrees`、`_SaturationScale`、`_ContrastGamma`、`_FresnelPower`、`_NoiseTilingScale`、`_ErosionSoftness` 与 `_FlowScrollSpeed` 运行时 MPB 覆写。

### 快速导入与命名空间

```csharp
using UnityEngine;
using VFXForge.Core.Layer2; // VfxRecipeAsset, VfxBillboardMode
using VFXForge.Core.Layer3; // VfxParamId, VfxParamBit, VfxParameterMask128, VfxParameterBlock, VfxParameterSchemaRegistry, VfxQualityPreset, VfxQualityPresetUtility, VfxLodTier, VfxSurfaceKind
using VFXForge.Core.Layer5; // VfxForge, VfxHandle, VfxPoolManager, VfxDirectorController, VfxSpawnContext, VfxImpactContext, VfxLifecyclePhase
```

### 三步生产接入
1. **一键物化导入的 JSON 配方**（Editor 菜单）：执行 `Tools/VFX-Forge/Materialize Imported JSON Recipes`，自动识别当前工程管线并生成原生材质、StyleProfile、RecipeAsset 与 Prefab。
2. **启动期注册并预热对象池**：`VfxForge.RegisterRecipe("fireball", prefab, recipeAsset, prewarmCount: 8);`
3. **战斗中一行零 GC 播放并监听回调**：
   ```csharp
   var overrides = VfxForge.CreateQualityPreset(VfxQualityPreset.Console_High)
       .WithEmissionGain(1.5f)
       .WithHitStopMs(45f)
       .WithSfxCueId(3012);

   VfxHandle handle = VfxForge.PlayProjectile("fireball", muzzlePos, hit, in overrides)
       .OnGameplayCue((ctrl, cueType, val) =>
       {
           if (cueType == "sfx") AudioService.PlayCue((int)val, ctrl.transform.position);
           if (cueType == "hitStopMs") CombatClock.TriggerHitStopMs(val);
       });
   ```

---

## 2. `VfxAutoMaterializer` 自动物化器与 UPM 相对路径资源定位

在 UPM（`Packages/com.vfxforge.core/`）、`Samples~/` 或 `.unitypackage`（`Assets/VFXForge/`）导出后，无需内置 `UnityProject`，直接导入目标 Unity 工程即可一键物化：

- **菜单入口**：`Tools/VFX-Forge/Materialize Imported JSON Recipes`
- **无参批处理入口（CI/自动化推荐）**：
  ```text
  -batchmode -quit -executeMethod VFXForge.Editor.Layer2.VfxAutoMaterializer.MaterializeAllImportedRecipesBatch
  ```
- **自动化物化流程（v2.0.1 UPM 感知升级）**：
  1. 调用 `VfxAutoMaterializer.DetectActiveRenderPipeline()` 自动识别 `Unity6_URP17` / `Unity2022_URP14` / `BuiltIn`。
  2. 调用 `VfxAutoMaterializer.DiscoverRecipeJsonAssetPaths()` **同时扫描并去重**以下目录（自动跳过 `invalid_*.json` 校验反例）：
     - `Packages/com.vfxforge.core/**/Recipes/*.json`（支持嵌入式、本地 `file:` 与只读 `PackageCache` 安装包）
     - `Packages/**/VFXForge/**/Recipes/*.json` 与 `Packages/**/Samples~/**/Recipes/*.json`
     - `Assets/**/VFXForge/**/Recipes/*.json`
  3. 资源定位通过 `VfxRecipeJsonCompiler.ResolvePoolAssetPath(relativeOrSubPath)` 按 4 级优先级自动解析贴图（含 6-Way 图集、Decal、法阵、刀光、`flare_01`、`spark_01`、`vfx_noise_domain_warp_1k` 等）与 OBJ 网格，**不再硬编码 `Assets/VFXForge/PoolAssets/`**：
     1. 直接传入的已存在 `Assets/...` 或 `Packages/...` 路径；
     2. 当前 UPM 包根相对路径：`<packageRoot>/PoolAssets/<rel>` 与 `<packageRoot>/Samples~/StarterVFX/PoolAssets/<rel>`；
     3. 项目目录：`Assets/VFXForge/PoolAssets/<rel>` 与 `Assets/Samples/**/PoolAssets/<rel>`；
     4. 最终兜底：按精确文件名与扩展名通过 `AssetDatabase.FindAssets` 在 `Packages/com.vfxforge.core` 与 `Assets/` 中精准匹配。
  4. **只写可写 `Assets/` 目录 & 严禁静默空材质**：所有物化产物（`Materials/`、`Style_<id>.asset`、`Recipe_<id>.asset`、`PF_<id>.prefab`）默认写入可写目录 **`Assets/VFXForge/Materialized/<recipeId>/`**（绝不向只读 `Packages/` 写盘）。若任何贴图或网格缺失，编译器直接产出 `M2_MISSING_POOL_ASSET` 错误并中止该配方的静默成功，确保零空贴图/粉红材质流入生产。
- **脚本化 API**（用于 CI/CD 或自定义导入管线）：
  ```csharp
  using VFXForge.Editor.Layer2;

  VfxRenderPipelineKind pipe = VfxAutoMaterializer.DetectActiveRenderPipeline();
  string shaderName = VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SixWayLitMV, pipe);
  string texAssetPath = VfxRecipeJsonCompiler.ResolvePoolAssetPath("01_RawCC0/kenney_particles/flare_01.png");
  VfxMaterializeSummary summary = VfxAutoMaterializer.MaterializeImportedRecipes();
  // summary.outputRootAssetPath == "Assets/VFXForge/Materialized"
  ```

---

## 3. 核心类型与回调事件速查

| 类型 | 定位 | 关键特性 |
| :--- | :--- | :--- |
| `VfxForge` | 静态全局门面 | 一行注册、预热、播放（`Play` / `PlayAtSurface` / `PlayProjectile` / `PlayAttached`）、`CreateQualityPreset(...)` 与参数发现 |
| `VfxPoolManager` | 零 GC 对象池 | 按 `recipeId` 池化、支持 `Prewarm`、自动回收并统计 `ActiveCount` / `PooledCount` / `PeakActiveCount` / `TotalReusedCount` |
| `VfxHandle` | 轻量值类型句柄 | 带 `PoolGeneration` 校验防垂悬引用；归还后 `IsValid` 立即变 `false`，支持链式 `.OnGameplayCue(...)` 等回调 |
| `VfxParameterBlock` | 64 参数运行时覆盖块 | `[Serializable] struct`，采用双 `ulong` **128-bit 稀疏掩码**（`_overrideMaskLo` + `_overrideMaskHi`），零 GC 无损序列化，100% 向下兼容 v1.0 `VfxParameterMask` |
| `VfxParamId` / `VfxParamBit` | 强类型参数常量与位索引 | 杜绝魔法字符串拼错，兼容完整域 ID、v1.0 旧域别名与短名别名 |
| `VfxParameterSchemaRegistry` | 64 参数元数据目录 | 8 大域静态只读表（`SchemaVersion = "2.0.0"`）+ `ToJsonSchema()`，与 Python/JSON Schema/MCP 100% ID 对齐 |
| `VfxQualityPresetUtility` | 5 档画质预设工厂 | 一键生成 `PC_Ultra / Console_High / Mobile_Mid / Mobile_Low / WebGL_Lite` 参数块与 Layer 7 预算红线 |
| `VfxDirectorController` | 导演与状态机组件 | 驱动 `OneShot` / `StartLoopEnd` / `CastTravelImpact`、全部 64 项参数（MPB 零材质泄漏）及 5 大生命周期/玩法回调 |

### 生命周期与玩法事件回调
`VfxDirectorController` 提供 5 个标准 C# 事件（归还对象池时 `ResetForPool()` 自动清空）：
- `OnStarted(VfxDirectorController)`
- `OnPhaseChanged(VfxDirectorController, VfxLifecyclePhase)`
- `OnImpactTriggered(VfxDirectorController, VfxImpactContext)`
- `OnGameplayCue(VfxDirectorController, string cueType, float value)` — 标准 `cueType` 包括 `"sfx"`（音效 ID）、`"hitStopMs"`（顿帧毫秒）、`"damageRadius"`（同步后的伤害半径米数）
- `OnCompleted(VfxDirectorController)`

---

## 4. 全量 8 大域 64 项自描述运行时参数总表（Schema v2.0.0）

所有参数均支持强类型链式构建（`.With*()`）、字符串键值读写（`TrySetFloat/Int/Bool/Color` & `TryGet*`，同时支持规范 ID 如 `"shader.fresnelPower"` 与短名 `"fresnelPower"`）以及 128-bit 稀疏覆盖合并（`ApplyFrom`）。

### 4.1 域 1：Spatial & Surface（空间与表面贴合，12 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `spatial.uniformScale` (`UniformScale`) | Float | `0.1 .. 10.0` | `1.0` | `ratio` | 根节点等比缩放倍率 |
| `spatial.aoeRadiusMeters` (`AoeRadiusMeters`) | Float | `0.2 .. 20.0` | `2.5` | `m` | AoE / 冲击波 / 护盾目标半径，自动保持 Decal `1.0~1.3x` 空间咬合 |
| `spatial.beamLengthMeters` (`BeamLengthMeters`) | Float | `0.5 .. 60.0` | `4.0` | `m` | 弹道/射线长度（联动 Trail / StripArc / Lightning 驱动器） |
| `spatial.arcAngleDegrees` (`ArcAngleDegrees`) | Float | `30 .. 360` | `240` | `deg` | 刀光 / 扇形扫掠弧角 |
| `spatial.heightScale` (`HeightScale`) | Float | `0.2 .. 5.0` | `1.0` | `ratio` | 叠加在 `uniformScale` 之上的 Y 轴垂直高度缩放倍率 |
| `spatial.yawOffsetDegrees` (`YawOffsetDegrees`) | Float | `-180 .. 180` | `0.0` | `deg` | 局部偏航角偏移（Y 轴） |
| `spatial.pitchOffsetDegrees` (`PitchOffsetDegrees`) | Float | `-90 .. 90` | `0.0` | `deg` | 局部俯仰角偏移（X 轴） |
| `spatial.rollOffsetDegrees` (`RollOffsetDegrees`) | Float | `-180 .. 180` | `0.0` | `deg` | 局部翻滚角偏移（Z 轴，用于斜劈刀光与倾斜旋涡） |
| `spatial.surfaceOffsetMeters` (`SurfaceOffsetMeters`) | Float | `0.005 .. 0.2` | `0.02` | `m` | 贴面 Decal 沿法线微偏移，防止 Z-fighting |
| `spatial.flipbookOriginUvY` (`FlipbookOriginUvY`) | Float | `0.0 .. 1.0` | `0.21` | `uv` | 6-Way 序列帧起爆原点 V 坐标 |
| `spatial.billboardMode` (`BillboardMode`) | Enum | `0 .. 2` | `0` | `enum` | `0=CameraFacingWorldUp, 1=NormalAxisLocked, 2=SurfacePlaneAligned` |
| `spatial.surfaceKind` (`SurfaceKind`) | Enum | `0 .. 7` | `0` | `enum` | `0=Default, 1=Stone, 2=Metal, 3=Wood, 4=Flesh, 5=Water, 6=Ground, 7=Energy` |

### 4.2 域 2：Timing & Choreography（节奏与时间编排，10 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `timing.tempoScale` (`TempoScale`) | Float | `0.2 .. 4.0` | `1.0` | `x` | 全局播放倍速（同步驱动导演时间轴与粒子 `simulationSpeed`） |
| `timing.startDelaySeconds` (`StartDelaySeconds`) | Float | `0.0 .. 5.0` | `0.0` | `s` | 播放前延迟保持时长（延迟期内保持 `Idle`） |
| `timing.startDuration` (`StartDuration`) | Float | `0.0 .. 5.0` | `0.5` | `s` | `StartLoopEnd` 的 `Start` 阶段时长 |
| `timing.loopDuration` (`LoopDuration`) | Float | `0.0 .. 60.0` | `1.5` | `s` | `Loop` 阶段时长；设为 `0` 进入无限循环模式直至 `StopLoop()` |
| `timing.endDuration` (`EndDuration`) | Float | `0.05 .. 5.0` | `0.6` | `s` | `End` 溶解收束阶段时长 |
| `timing.castDuration` (`CastDuration`) | Float | `0.0 .. 5.0` | `0.35` | `s` | `CastTravelImpact` 的蓄力前摇时长 |
| `timing.travelSpeedMetersPerSec` (`TravelSpeedMetersPerSec`) | Float | `1.0 .. 120.0` | `9.0` | `m/s` | 弹道飞行速度，按起终点距离自动反算 `travelDuration` |
| `timing.impactDelaySeconds` (`ImpactDelaySeconds`) | Float | `0.0 .. 5.0` | `0.0` | `s` | 受击阶段与 Impact Cue 的额外延迟 |
| `timing.fadeInRatio` (`FadeInRatio`) | Float | `0.01 .. 0.8` | `0.15` | `ratio` | Cue 归一化淡入占比，控制透明度平滑渐显 |
| `timing.deterministicSeed` (`DeterministicSeed`) | Int | `0 .. 999999` | `1337` | `seed` | 确定性 PRNG 随机种子，同步写入所有子 `ParticleSystem` |

### 4.3 域 3：Visual & Color Grading（视觉色彩与调色，10 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `visual.primaryColorHdr` (`PrimaryColorHdr`) | ColorHdr | `0 .. 16` | `(2.4, 0.85, 0.22, 1)` | `hdr_rgba` | 主 HDR 发光色（MPB 写入 `_PrimaryColor` / `_EmissionColor` / `_BoltColor`） |
| `visual.secondaryColorHdr` (`SecondaryColorHdr`) | ColorHdr | `0 .. 16` | `(0.95, 0.18, 0.06, 1)` | `hdr_rgba` | 辅 HDR 边缘 / 余焰色（MPB 写入 `_SecondaryColor`） |
| `visual.tertiaryAccentColorHdr` (`TertiaryAccentColorHdr`) | ColorHdr | `0 .. 16` | `(3.2, 2.6, 1.9, 1)` | `hdr_rgba` | 高亮核心 / 第三点缀 HDR 色（MPB 写入 `_CoreHotColor` / `_TertiaryColor`） |
| `visual.smokeAlbedoTint` (`SmokeAlbedoTint`) | Color | `0 .. 1` | `(0.32, 0.29, 0.30, 1)` | `rgba` | 6-Way 烟雾底色与地表灰烬色（`_SmokeAlbedo` / `_AlbedoTint`） |
| `visual.smokeShadowTint` (`SmokeShadowTint`) | Color | `0 .. 1` | `(0.06, 0.05, 0.07, 1)` | `rgba` | 6-Way 烟雾暗部/背光阴影色（`_ShadowTint`） |
| `visual.emissionGain` (`EmissionGain`) | Float | `0.0 .. 8.0` | `1.0` | `x` | 自发光强度倍率（`_EmissionIntensity` / `_EmissionGain`） |
| `visual.alphaScale` (`AlphaScale`) | Float | `0.0 .. 3.0` | `1.0` | `x` | 全局透明度倍率（`_Opacity` / `_AlphaScale`） |
| `visual.hueShiftDegrees` (`HueShiftDegrees`) | Float | `-180 .. 180` | `0.0` | `deg` | Shader 实时色相旋转角度（`_HueShiftDegrees`） |
| `visual.saturationScale` (`SaturationScale`) | Float | `0.0 .. 2.5` | `1.0` | `x` | Shader 实时饱和度倍率（`_SaturationScale`） |
| `visual.contrastGamma` (`ContrastGamma`) | Float | `0.3 .. 3.0` | `1.0` | `gamma` | Shader 实时对比度 Gamma 曲线（`_ContrastGamma`） |

### 4.4 域 4：Shader & Material Stylization（着色器与材质风格化，10 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `shader.erosionSharpness` (`ErosionSharpness`) | Float | `0.05 .. 2.0` | `0.35` | `ratio` | 侵蚀/溶解边缘锐度（反向推导 `_ErosionSoftness`；兼容旧别名 `visual.erosionSharpness`） |
| `shader.erosionSoftness` (`ErosionSoftness`) | Float | `0.01 .. 0.8` | `0.18` | `ratio` | 直接控制溶解边缘羽化宽度（`_ErosionSoftness`，显式覆写优先于 `erosionSharpness`） |
| `shader.distortionStrength` (`DistortionStrength`) | Float | `0.0 .. 2.0` | `1.0` | `x` | 热扭曲与 Domain Warp 强度倍率（兼容旧别名 `visual.distortionStrength`） |
| `shader.lightingResponse` (`LightingResponse`) | Float | `0.0 .. 3.0` | `1.2` | `x` | 6-Way 定向光响应强度（兼容旧别名 `visual.lightingResponse`） |
| `shader.ambientGiStrength` (`AmbientGiStrength`) | Float | `0.0 .. 2.0` | `0.55` | `x` | 球谐环境光 GI 补光强度（`_AmbientStrength`） |
| `shader.softParticleFade` (`SoftParticleFade`) | Float | `0.01 .. 3.0` | `0.35` | `m` | 深度软粒子淡出距离（兼容旧别名 `visual.softParticleFade`） |
| `shader.fresnelPower` (`FresnelPower`) | Float | `0.5 .. 8.0` | `2.2` | `pow` | 边缘 Fresnel 衰减幂次（`_FresnelPower`） |
| `shader.flowScrollSpeedU` (`FlowScrollSpeedU`) | Float | `-5.0 .. 5.0` | `0.0` | `uv/s` | UV 流动 U 轴速率（写入 `_FlowScrollSpeed.x`） |
| `shader.flowScrollSpeedV` (`FlowScrollSpeedV`) | Float | `-5.0 .. 5.0` | `0.45` | `uv/s` | UV 流动 V 轴速率（写入 `_FlowScrollSpeed.y`） |
| `shader.noiseTilingScale` (`NoiseTilingScale`) | Float | `0.2 .. 8.0` | `1.0` | `x` | 侵蚀与扭曲噪波平铺缩放（`_NoiseTilingScale`） |

### 4.5 域 5：Physics & Kinematics（物理与运动学，6 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `physics.gravityMultiplier` (`GravityMultiplier`) | Float | `-2.0 .. 5.0` | `1.0` | `g` | 粒子重力倍率（负值产生热上升火星/漂浮尘埃） |
| `physics.airDrag` (`AirDrag`) | Float | `0.0 .. 10.0` | `0.4` | `1/s` | 空气阻力速度阻尼（驱动 `limitVelocityOverLifetime.dragMultiplier`） |
| `physics.burstInitialSpeed` (`BurstInitialSpeed`) | Float | `0.0 .. 30.0` | `4.5` | `m/s` | 粒子爆发初速度（驱动 `main.startSpeedMultiplier`） |
| `physics.angularSpinSpeed` (`AngularSpinSpeed`) | Float | `-720 .. 720` | `90.0` | `deg/s` | 碎片与粒子角速度（驱动 `rotationOverLifetime.zMultiplier`） |
| `physics.bounceElasticity` (`BounceElasticity`) | Float | `0.0 .. 1.0` | `0.35` | `ratio` | 物理碎石与火星碰撞回弹系数（`collision.bounceMultiplier`） |
| `physics.turbulenceStrength` (`TurbulenceStrength`) | Float | `0.0 .. 5.0` | `0.6` | `m/s` | 湍流扰动场强度（驱动 `noise.strengthMultiplier`） |

### 4.6 域 6：Lighting & Post-FX Feedback（灯光与镜头反馈，6 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `feedback.enableDynamicLight` (`EnableDynamicLight`) | Bool | `false / true` | `true` | `bool` | 开关导演管理的瞬态点光脉冲 |
| `feedback.lightIntensityScale` (`LightIntensityScale`) | Float | `0.0 .. 4.0` | `1.0` | `x` | 瞬态点光峰值亮度倍率 |
| `feedback.lightRangeScale` (`LightRangeScale`) | Float | `0.2 .. 4.0` | `1.0` | `x` | 瞬态点光照射半径倍率 |
| `feedback.enableCameraShake` (`EnableCameraShake`) | Bool | `false / true` | `true` | `bool` | 开关微震屏偏移输出 `CurrentCameraShakeOffset` |
| `feedback.cameraShakeAmplitude` (`CameraShakeAmplitude`) | Float | `0.0 .. 0.5` | `0.06` | `m` | 微震屏峰值振幅 |
| `feedback.cameraShakeDuration` (`CameraShakeDuration`) | Float | `0.0 .. 1.0` | `0.16` | `s` | 微震屏衰减窗口时长 |

### 4.7 域 7：Platform Quality & LOD（平台画质与 LOD，6 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `quality.qualityPreset` (`QualityPreset`) | Enum | `0 .. 4` | `1` (`Console_High`) | `enum` | `0=PC_Ultra, 1=Console_High, 2=Mobile_Mid, 3=Mobile_Low, 4=WebGL_Lite` |
| `quality.lodTier` (`LodTier`) | Enum | `0 .. 2` | `0` (`High`) | `enum` | `0=High`, `1=Medium`（粒子率≤0.8x）, `2=Low`（粒子率≤0.5x 且关闭扭曲与碎石） |
| `quality.particleRateMultiplier` (`ParticleRateMultiplier`) | Float | `0.0 .. 2.0` | `1.0` | `x` | 粒子发射速率与 Burst 数量倍率 |
| `quality.enableDistortionPass` (`EnableDistortionPass`) | Bool | `false / true` | `true` | `bool` | 开关屏幕热扭曲/折射 Pass |
| `quality.enableDebris` (`EnableDebris`) | Bool | `false / true` | `true` | `bool` | 开关碎石/物理溅射子模块 |
| `quality.enableDecal` (`EnableDecal`) | Bool | `false / true` | `true` | `bool` | 开关地表焦痕/裂纹 Decal 子模块 |

### 4.8 域 8：Gameplay & Audio Hooks（玩法与音频联动，4 项）

| 参数 ID（`VfxParamId` 常量） | 类型 | 合法范围 | 默认值 | 单位 | 运行时作用 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `gameplay.decalLifetimeSeconds` (`DecalLifetimeSeconds`) | Float | `0.2 .. 30.0` | `3.0` | `s` | 地表 Decal 持续时长（兼容旧别名 `quality.decalLifetimeSeconds`） |
| `gameplay.hitStopMs` (`HitStopMs`) | Float | `0.0 .. 250.0` | `0.0` | `ms` | 命中顿帧时长，通过 `OnGameplayCue("hitStopMs", ms)` 通知战斗逻辑 |
| `gameplay.sfxCueId` (`SfxCueId`) | Int | `0 .. 9999` | `0` | `id` | 关联音效事件 ID，通过 `OnGameplayCue("sfx", id)` 触发音频系统 |
| `gameplay.damageRadiusSyncRatio` (`DamageRadiusSyncRatio`) | Float | `0.5 .. 2.0` | `1.0` | `ratio` | 玩法伤害判定半径同步倍率，通过 `OnGameplayCue("damageRadius", meters)` 与 `EffectiveDamageRadiusMeters` 暴露 |

---

## 5. 五档跨平台画质预设红线与每谱系粒子/Overdraw 参考表（`VfxQualityPresetUtility`）

### 5.1 全局画质档位红线（`GetBudgetRedline`）

| 预设 (`VfxQualityPreset`) | 推荐 LOD | Burst / Compact 三角面红线 | 活跃粒子红线 | 批处理红线 | 贴图显存红线 | 粒子默认倍率 | 动态光 / 扭曲 / 碎石 / Decal |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `PC_Ultra` (0) | `High` | `2500 / 800` | `<= 180` | `<= 8` | `<= 24.0 MB` | `1.25x` | 开 / 开 / 开 / 开 |
| `Console_High` (1) | `High` | `2000 / 700` | `<= 150` | `<= 7` | `<= 20.0 MB` | `1.00x` | 开 / 开 / 开 / 开 |
| `Mobile_Mid` (2) | `Medium` | `1200 / 500` | `<= 90` | `<= 5` | `<= 12.0 MB` | `0.75x` | 开 / 关 / 开 / 开 |
| `Mobile_Low` (3) | `Low` | `600 / 300` | `<= 48` | `<= 4` | `<= 8.0 MB` | `0.45x` | 关 / 关 / 关 / 开 |
| `WebGL_Lite` (4) | `Low` | `500 / 250` | `<= 36` | `<= 3` | `<= 6.0 MB` | `0.35x` | 关 / 关 / 关 / 关 |

### 5.2 五档画质 × 六大谱系粒子上限与 Overdraw 参考表（`GetArchetypeBudget`）

针对不同谱系的几何复杂度与屏幕透明叠加特征，`VfxQualityPresetUtility.GetArchetypeBudget(preset, archetype)` 提供精细务实的单特效参考预算（尤其适合 `Console_High` 与 `Mobile_Mid` 实战项目做性能门禁与 TA 验收）：

| 谱系 (`VfxArchetype`) | `PC_Ultra`<br>(粒子 / 面数 / 批次 / Overdraw / VRAM) | `Console_High`（主机/PC高）<br>(粒子 / 面数 / 批次 / Overdraw / VRAM) | `Mobile_Mid`（中端移动）<br>(粒子 / 面数 / 批次 / Overdraw / VRAM) | `Mobile_Low`<br>(粒子 / 面数 / 批次 / Overdraw / VRAM) | `WebGL_Lite`<br>(粒子 / 面数 / 批次 / Overdraw / VRAM) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `Burst_Impact`（爆发/撞击/水花） | `180 / 2500 / 8 / 6.0x / 24 MB` | **`140 / 2000 / 7 / 5.0x / 20 MB`** | **`80 / 1200 / 5 / 3.5x / 12 MB`** | `44 / 600 / 4 / 2.5x / 8 MB` | `32 / 500 / 3 / 2.0x / 6 MB` |
| `Slash_Trail`（刀光/挥砍拖尾） | `80 / 800 / 5 / 4.0x / 12 MB` | **`64 / 700 / 4 / 3.5x / 10 MB`** | **`40 / 480 / 3 / 2.5x / 6 MB`** | `24 / 280 / 3 / 2.0x / 4 MB` | `18 / 220 / 2 / 1.5x / 3 MB` |
| `Projectile_Beam`（弹道/射线） | `120 / 800 / 6 / 4.5x / 14 MB` | **`96 / 700 / 5 / 4.0x / 12 MB`** | **`56 / 480 / 4 / 3.0x / 8 MB`** | `32 / 280 / 3 / 2.0x / 5 MB` | `24 / 240 / 3 / 1.8x / 4 MB` |
| `Zone_Shield_Aura`（法阵/护盾/光环） | `110 / 800 / 6 / 5.0x / 16 MB` | **`90 / 700 / 5 / 4.0x / 14 MB`** | **`52 / 500 / 4 / 3.0x / 9 MB`** | `30 / 300 / 3 / 2.0x / 6 MB` | `20 / 240 / 2 / 1.5x / 4 MB` |
| `Continuous_Fluid_Env`（持续流体/环境） | `160 / 2400 / 7 / 5.5x / 22 MB` | **`128 / 1800 / 6 / 4.5x / 18 MB`** | **`72 / 1100 / 5 / 3.0x / 11 MB`** | `40 / 550 / 4 / 2.2x / 7 MB` | `28 / 450 / 3 / 1.8x / 5 MB` |
| `Status_Interaction`（状态/拾取闪光） | `72 / 640 / 5 / 3.5x / 10 MB` | **`56 / 560 / 4 / 3.0x / 8 MB`** | **`36 / 400 / 3 / 2.2x / 6 MB`** | `20 / 240 / 2 / 1.6x / 4 MB` | `16 / 200 / 2 / 1.2x / 3 MB` |

```csharp
// 运行时或 Editor 验收工具按谱系查询参考预算
VfxArchetypeBudgetReference splashBudget = VfxQualityPresetUtility.GetArchetypeBudget(
    VfxQualityPreset.Console_High,
    VfxArchetype.Burst_Impact);
// splashBudget.MaxParticles == 140, splashBudget.MaxOverdrawLayers == 5.0f
```

---

## 6. 实战 C# 范例

### 范例 1：弹道撞击表面 + `OnGameplayCue` 联动音效与顿帧
```csharp
public void FireArcaneBolt(Transform muzzle, Vector3 aimDir, float maxRange)
{
    if (Physics.Raycast(muzzle.position, aimDir, out RaycastHit hit, maxRange))
    {
        var overrides = VfxParameterBlock.Empty
            .WithTravelSpeed(22.0f)
            .WithSurfaceOffset(0.025f)
            .WithSurfaceKind(VfxSurfaceKind.Stone)
            .WithAoeRadius(2.8f)
            .WithDamageRadiusSyncRatio(1.1f)
            .WithHueShiftDegrees(-25.0f)
            .WithFresnelPower(3.2f)
            .WithHitStopMs(55.0f)
            .WithSfxCueId(2048);

        VfxHandle handle = VfxForge.PlayProjectile("storm_bolt", muzzle.position, hit, in overrides);
        handle.OnGameplayCue((ctrl, cueType, val) =>
        {
            if (cueType == "sfx") Debug.Log($"[Audio] Trigger SFX Cue #{(int)val}");
            else if (cueType == "hitStopMs") Debug.Log($"[Combat] Hit-Stop {val}ms");
            else if (cueType == "damageRadius") Debug.Log($"[Combat] Damage Sphere R={val:F2}m");
        });
    }
}
```

### 范例 2：按运行平台一键套用 5 档画质预设并叠加局部微调
```csharp
public void SpawnPlatformAwareExplosion(Vector3 pos, VfxQualityPreset platformTier)
{
    var block = VfxQualityPresetUtility.CreateParameterBlock(platformTier)
        .WithHeightScale(1.35f)
        .WithStartDelay(0.08f)
        .WithSaturationScale(1.15f)
        .WithTurbulenceStrength(1.2f);

    var impact = VfxImpactContext.Create(pos, Vector3.up, Vector3.down);
    VfxForge.PlayAtSurface("hellfire_burst", in impact, in block);
}
```

### 范例 3：持续护盾（无限循环 + 手动 `StopLoop()` 溶解收束）
```csharp
private VfxHandle _activeShield;

public void ActivateManaShield(Transform characterCenter)
{
    var overrides = VfxParameterBlock.Empty
        .WithStartDuration(0.35f)
        .WithInfiniteLoop()
        .WithEndDuration(0.55f)
        .WithAoeRadius(1.9f)
        .WithFresnelPower(2.8f)
        .WithFlowScrollSpeedV(0.65f);

    _activeShield = VfxForge.PlayAttached("arcane_ward", characterCenter, in overrides);
}

public void DeactivateManaShield()
{
    if (_activeShield.IsValid) _activeShield.StopLoop();
}
```

### 范例 4：供 AI 编程助手 / MCP 自动发现全部 64 项参数
```csharp
public static string ExportV2SchemaForAi()
{
    // 返回 schemaVersion="2.0.0", parameterCount=64 的完整自描述 JSON Schema
    return VfxForge.ExportParameterSchemaJson(prettyPrint: true);
}
```

---

## 7. 接入红线提醒
1. **切勿直接修改 `renderer.material`**：所有运行时视觉参数必须通过 `VfxHandle.SetFloat/SetColor/ApplyParameters` 经 `MaterialPropertyBlock` 驱动，零材质实例泄漏。
2. **严禁跨风格谱系强换 StyleProfile**：`DarkARPG_Realistic` 与 `Anime_Cel` 跨谱系切换会被 Layer 3 硬拒（`HARD REJECT`）。
3. **128-bit 稀疏掩码序列化**：`VfxParameterBlock` 使用 `_overrideMaskLo` 与 `_overrideMaskHi` 双 `ulong` 存储，可直接被 Unity Prefab / ScriptableObject / `JsonUtility` 无损持久化，支持最多 128 项参数零 GC 扩展。
4. **始终先判 `handle.IsValid`**：对象池归还后 `PoolGeneration` 立即递增，旧句柄自动失效并安全空操作。
