# com.vfxforge.core

`com.vfxforge.core` 是 **VFX-Forge** 的独立 Unity Package Manager (UPM) 核心包占位目录，面向**全类型 6 大特效谱系 × 3 类生命周期 × 4 大渲染载体**。

- **零外部包依赖**：`package.json` 不引用任何仓库外部路径。
- **规划职责（Phase 2 启用）**：
  - Layer 2：全类型原子子特效模块接口契约（`Burst_Impact` / `Slash_Trail` / `Projectile_Beam` / `Zone_Shield_Aura` / `Continuous_Fluid_Env` / `Status_Interaction`）；
  - Layer 3：同画风族有界迁移 `StyleProfile` ScriptableObject；
  - Layer 5：三类生命周期状态机（`OneShot`、`Start → Loop → End`、`Cast → Travel → Impact`）与毫秒级错拍导演控制器；
  - Layer 7：15~20 异构技能并发性能预算采样器。
