# 计划：素材路线下一步

## 背景
- 用途已定：A，只放进自己的游戏或项目里用。
- 调研结论见 `.ffpane/briefs/result-vfx-asset-sources.md`：
  - 路线可行。按 Asset Store EULA，素材修改后放进自己的游戏是允许的；CC0、MIT 没有限制。这条是二手结论，EULA 原文没能直接读到，建议你自己看一次 https://unity.com/legal/as-terms 第 2 节。
  - 最大的风险不在许可，而在兼容性：商店页写的"URP 兼容"是发布者自己声明的，需要实测。Particle Pack 导入时会覆盖项目设置。
  - 旧调研的"不用 flipbook"限制应该放弃。
- 限制：Asset Store 的下载和购买要用你的账号登录，窗口没法代办，**下载这一步只能你来做**。

## 要决定的事
第一批先做多大范围。

## 选项
1. **先做免费 5 个（推荐）**
   - 素材：Brackeys VFX Bundle、Unity Particle Pack、VFX Graph Additions、SOLODREAM 免费火球包、Hovl Magic Effects FREE。
   - 分工：你下载到一个隔离目录；执行窗口在 `vfx-lab` 的副本工程里逐个实测 URP 14 兼容性（会不会变粉、HDR 和 Bloom 有没有反应），截图存档；同时写一个 Editor 工具，把粒子和 VFX Graph 的参数导出成 JSON，改完再写回去。这是"换零件、调参数"的基础，大模型只改 JSON，不直接改 YAML。
   - 影响：不花钱，大约验证到"拆零件、改参数、回写"这条链路能不能跑通。
2. **免费 5 个加付费首批一起做**
   - 付费首批：Cartoon FX Remaster $30、VFX Graph Mega Pack Vol.3、UNI VFX $23.99 等，约 $100~150。
   - 影响：素材面更广、质量更高，但工具链还没验证就先花钱。
3. **只拿 Unity Particle Pack 一个包打样**
   - 只做参数导出和回写工具，加一个火球改造样例。
   - 影响：最小、最快，但兼容性的面覆盖不到。
4. **先暂停**：你先读一遍 EULA 原文，再决定。

## 我的建议
选 1。先用免费素材把"导入、实测、参数 JSON 化、大模型调参、回写、截图对比"这条链跑通，再决定买哪些付费包。
