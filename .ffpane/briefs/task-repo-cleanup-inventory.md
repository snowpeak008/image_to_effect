# 规划任务：仓库清理盘点（只盘点、只出方案，不删任何东西）

## 背景
Tony 说过去的开发一直做不好，仓库里可能有不少垃圾内容。要求是：有用的留下，没用的清理。
路线已经转向：用现成特效素材做二次开发，见 `.ffpane/briefs/plan-next-step-asset-route.md` 和 `.ffpane/briefs/result-vfx-asset-sources.md`。旧路线是让大模型从零生成特效、全程序化、不用 flipbook，相关的大量产物可能已经过时。

仓库根目录：`D:\WorkWork\Assist\image_to_smart`。远端：GitHub `snowpeak008/image_to_effect`。

## 已知情况
- 工作区里 `project/`（原主 Unity 工程）有 882 个文件处于**删除状态但没提交**，HEAD 里还是完整的。Tony 还没说是不是有意删的。
- `vfx-lab/` 是独立沙盒，未入库，里面有 Asset Store 素材（Hun0FX、Vefects）。
- `vfx-lab-assets/` 由执行窗口正在新建，**不在本次盘点范围**。
- `.gitignore` 正在由执行窗口追加三行，不要动它。
- 顶层还有：`apps/ services/ src/ tests/ tools/ eng/ artifacts/ batches/ test-results/ research/ docs/ ArtSource/ .workbench/`，以及 `VFXComposer.sln` 等 .NET 工程文件。

## 要做的
1. 按顶层目录和主要子目录逐个盘点。每项给出：
   - 是什么、多大（文件数、体积）；
   - 是否入库，或者是未跟踪、已修改、已删除；
   - 最后改动时间（看 git log）；
   - 被谁引用：sln、csproj、脚本、文档里的引用关系。
2. 判断每项属于哪一类：
   - **留**：新路线还用得上，或者是有价值的经验沉淀（比如设计契约里的教训、调研文档、`DEV_MEMORY.md`）；
   - **归档**：旧路线的东西，以后可能参考，但不该再占主目录。建议统一移到 `archive/` 或打 git tag 后删除；
   - **删**：生成物、日志、缓存、测试产物、重复副本、临时场景（如 `InitTestScene*.unity`）；
   - **待 Tony 定**：拿不准的。
3. 单独查一件事：git 历史里有没有提交过第三方付费或 Asset Store 素材（按 EULA 不能进公开仓库）。查 HEAD 和历史中 `project/Assets` 下像第三方包的目录。只报告，不改历史。
4. 单独评估 `project/` 那 882 个删除：里面是什么、新路线还需不需要；给建议是提交删除、从 git 恢复，还是部分恢复。
5. 估算清理后能省多少体积和文件数。

## 约束
- **只读**。不删、不移、不改任何文件，不做任何 git 写操作。
- 结论写成 brief：`.ffpane/briefs/result-repo-cleanup-inventory.md`：
  - 总表：路径、类别、理由、体积、证据；
  - 按"删、归档、待 Tony 定"分组的执行清单，可以直接交给执行窗口照做；
  - 风险提示：哪些删了不能从 git 找回（未跟踪文件）。
- 完成后 `ffpane_report` done，附路径，带 closeAfter。
