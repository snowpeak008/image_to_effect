# 冰刺爆发契约：未答决策

状态：`RESOLVED`（2026-09-15）  
契约：`ice_spike_burst_contract.json`（`ice_spike_burst_3d`）  
本文件不写、不改任何 Unity 资产（含 `vfx-lab/` 与 `project/`）。

---

## D-NEEDLES-OCCLUSION — 已点名 **A_MESH**

层：`needles`。用户 2026-09-15 点名 **A_MESH**。

正式捕获像素：光针用网格族。细棱柱与 `crystal_body` 深度互遮，从晶隙穿出。峭点对稿按这个审。Bloom-off 仍须看见从晶隙穿出的针。

落选：

| 代号 | 状态 |
|---|---|
| **B_MATERIAL** | 落选。程序化叠加线、无深度互遮，不得当正式像素。 |
| **C_MESH_CAPTURE_MATERIAL_L2** | 落选。不得把无互遮材质针称作网格针的等价占位。 |

---

## 已锁、不需再点名

- **`shards`**：观感锁死——少量多面碎晶、从核径向弹出后改直落、禁圆点、禁堆沙。`cpu_particles` ↔ `gpu_particles` 只有在上述像素不变时才算允许替换。
- **`frost_pool`**：观感锁死——底部一小摊接地霜池，不是落选 A 的整块霜冠。`material` ↔ 贴地 `mesh` 只有在上述像素不变时允许。
- **可选 `veil`**：不进剪影权、不进必选闭集。接地雾由 `frost_pool` 柔部承担；若另加 veil，必须贴地下沉且暗于核。
- **`launch` / `end` / 抛屑造型**：未出稿。禁止用峭点静帧顶替。不在本表发明样子。
