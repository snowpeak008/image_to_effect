# 调研结果：现成特效素材来源（用途 A：仅自家游戏内使用）

> 方法说明：本窗口只读，仅用 WebSearch；unity.com、github.com、discussions.unity.com 的 WebFetch 被网络策略拦截，**未能直读 EULA 原文和 GitHub 许可文件**，下文凡来自搜索摘要而非原文的标"二手"。评分/价格为搜索时快照，下单前以商店页为准。未核实项一律标"未核实"。

## 结论（先看）
1. **路线可行。** 用途 A 下，Asset Store 标准 EULA（付费/免费）允许把素材修改后放进自己的游戏；CC0 / MIT / Unlicense 无障碍。
2. **URP 14（2022.3）最稳的组合：** Unity 官方 Particle Pack（免费，商店页标 2022.3 URP 兼容）+ Cartoon FX Remaster（$30，URP 明确支持）+ Gabriel Aguiar 的 VFX Graph Mega Pack Vol.3（商店页标 2022.3.62f2 URP 兼容，与本工程版本几乎一致）+ CC0 贴图（Kenney / Brackeys 合集 / Unity Labs 老 flipbook / VFX Graph Additions）。
3. **旧调研"全程序化、不用 flipbook"取向：** 新路线下应放弃该限制。理由：现成包本身大量依赖 flipbook/贴图（Kenney、Cartoon FX 等）；"换贴图"正是二次开发的主要手段。保留的部分：仍应把现成包的 Shader 与发射参数当"零件"拆出，而非整包照搬。
4. **最大风险不是许可，是兼容性与信息可信度：** 部分包"URP 兼容"只在商店页声明，需在沙盒工程里实测（粉材质、HDR/Bloom 响应）；"免费分享"站（unityunreal、unityassetcollection 等）大量是盗版转载，一律不用。

## 一、法律核对

### 1. Unity Asset Store EULA（二手，原文页 https://unity.com/legal/as-terms 未能读取）
- 来源：https://unity.com/legal/as-terms ；FAQ https://assetstore.unity.com/browse/eula-faq ；旧版 https://unity.com/legal/as-terms-legacy
- 搜索摘要给出的要点：
  - 授权为非独占、不可转让、全球、永久；允许把 Asset 与"大量、原创、非来自 Asset Store 的内容"合并进你的作品（incorporate）。
  - ToS 禁止 copy/modify/distribute/转售"Asset"本身，**除非 EULA 或提供者许可另有允许**；EULA 本身授予放进作品的使用权。
  - Unity 论坛引用的 EULA FAQ：**SDK 类**未经发布者同意不得修改；**非 SDK 内容（贴图、模型、粒子）可自由修改**。Unity 员工在旧帖也答复"修改后用于游戏完全没问题"（二手，https://discussions.unity.com/t/asset-store-eula-issue/495288 ）。
  - 席位：Extension Assets（编辑器扩展/脚本/服务）单席位最多 2 台电脑（§2.3.2，二手）；多人使用需按席位购买。特效包通常属内容类，但商店页里 Particle Pack 标的 license type 是 "Extension Asset"（二手），**多人协作时按席位买**。
  - 再分发：**不得分发源素材**（开源仓库、给别人的 unitypackage、会让玩家可从构建中提取素材的 mod 支持）。FAQ：设计成让终端用户提取素材的产品不算"incorporated"。
- 对用途 A 的结论：单人/团队自用游戏，**修改后放进游戏并发布构建 = 允许**；**不要把素材放进公开仓库**（私有仓库内团队共享需符合席位数）。
- 未核实：EULA §2.2 的精确原文措辞、"Seat"定义。建议 Tony 打开原文页一次确认。

### 2. Unity Companion License（官方包/样例）
- 来源：https://unity.com/legal/licenses/unity-companion-license ；VFX Graph 包声明 https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@10.2/license/LICENSE.html
- 要点（二手）：授予全球、非独占、免费的复制/修改/衍生作品权；**限定在 Unity 引擎许可下创作、使用、分发内容**；"衍生作品"指对 Software 本身的衍生，**不含你用它做的游戏/内容**（v1.3 措辞）。
- 用途 A 结论：在 Unity 内用 VFX Graph 包样例，改后放进游戏 = 允许。**不得拿出 Unity 外使用。** 老版 v1.0 有"衍生作品权利转让给 Unity"条款，有争议，但只涉及对包代码本身的衍生，不涉及你的游戏内容。
- Spaceship Demo 为 Companion License，且是 HDRP 工程（二手：https://discussions.unity.com/t/unite-now-building-effects-with-vfx-graph-in-the-spaceship-demo/788107 ），其 VFX 贴图来自早期 CC0 包。

## 二、推荐清单（22 条）

URP 兼容列：**直接** = 商店页/官方声明 2022.3 URP 兼容；**转换** = 需升级材质/改 Shader；**不可用**。"依据"含评分/评论（快照，二手）。

### A. Unity 官方
| # | 名称 | 链接 | 许可 | 价格 | 2D/3D | 技术 | URP | 质量依据 | 可拆零件 |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Particle Pack (Starter Assets) | https://assetstore.unity.com/packages/vfx/particles/particle-pack-starter-assets-127325 | Asset Store EULA | 免费 | 3D | Shuriken + Shader | **直接**（页标 2022.3 URP 兼容，Built-in 标不兼容）；最新 v3.3 | 4/5，356 评；收藏 18767；**坑：导入会覆盖 Input/Gravity 等项目设置，先在空工程导入** | 贴图、Shader、发射模板（火、爆炸、魔法） |
| 2 | VFX Graph Additions（VFX Graph 包 Samples） | https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@12.0/manual/sample-content.html | 包为 Unity Companion License；其中贴图集标 **CC0**（文档原话） | 免费 | 3D/通用 | VFX Graph + Shader Graph flipbook | **直接**（VFX Graph 14 随 URP 14 可用；样例版本以包内为准，未在 14.0.12 实测） | 官方；含 flipbook 采样 helper、软粒子 helper、火/烟/火花/电示例（二手） | 贴图(CC0)、flipbook Shader Graph、整体模板 |
| 3 | VFX Graph Learning Templates | https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/sample-content.html | Companion License（推断，未核实样例单独许可） | 免费 | 3D | VFX Graph | **需转换/未核实**：文档称需 VFX Graph 17.0（Unity 6）及以上，**2022.3 不能直接导入** | 官方教学向 | 仅可借鉴思路 |
| 4 | Unity Labs Paris 免费 VFX 图像序列/flipbook | https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks | **CC0**（搜索摘要，原页未能读取） | 免费 | 2D 贴图 | flipbook/EXR/TGA 序列（爆炸×4、FireBall01、烟若干） | 贴图类，**直接** | 老帖，下载链接可能已迁移（未核实） | 贴图 |
| 5 | Spaceship Demo / VFX Graph Samples（旧） | 见上 Unity 论坛帖 | Companion License | 免费 | 3D | VFX Graph | **不可用**（HDRP 工程） | — | 仅贴图（CC0 部分） |

### B. Asset Store 免费
| # | 名称 | 链接 | 许可 | 价格 | 2D/3D | 技术 | URP | 质量依据 | 可拆零件 |
|---|---|---|---|---|---|---|---|---|---|
| 6 | Magic Effects FREE（Hovl Studio） | https://assetstore.unity.com/packages/vfx/particles/spells/magic-effects-free-247933 | EULA | 免费 | 3D | Shuriken | **直接**（页标；有评论称导入后粉材质，需转 URP 材质并开 alpha clipping） | 5/5，60 评 | 发射模板、Shader |
| 7 | Free Quick Effects Vol.1（Gabriel Aguiar） | https://assetstore.unity.com/packages/vfx/particles/free-quick-effects-vol-1-304424 | EULA | 免费 | 3D | 未核实 | 未核实 | 2024-12 发布 | 整体模板 |
| 8 | [Free] VFX Particles: Fireball Pack（SOLODREAM） | https://assetstore.unity.com/packages/vfx/particles/fire-explosions/free-asset-vfx-particles-fireball-pack-263814 | EULA | 免费 | 3D | **VFX Graph**，2021+ | 页称 2021+ 可用，URP 未逐项核实 → **需实测** | 2023-11 更新；**与本项目火球契约直接相关** | 火球整体模板、发射模式 |
| 9 | Free Stylized Impacts and Explosions URP（Captivest） | https://assetstore.unity.com/packages/vfx/free-stylized-impacts-and-explosions-urp-385882 | EULA | 免费 | 3D | 未核实 | **仅 URP**（Built-in 标不兼容） | 未核实评分 | 打击/爆炸模板 |
| 10 | Projectile Factory for Unique Projectiles Vol.1~3 | https://assetstore.unity.com/packages/vfx/particles/projectile-factory-for-unique-projectiles-vol-1-by-gabriel-aguia-289880 | EULA | 免费 | 3D | 未核实 | **依赖其他 Asset Store 包才能工作**（搜索摘要）→ 先看页面 | 未核实 | 投射物模板 |

### C. Asset Store 付费（3D）
| # | 名称 | 链接 | 许可 | 价格 | 技术 | URP | 质量依据 | 可拆零件 |
|---|---|---|---|---|---|---|---|---|
| 11 | Cartoon FX Remaster（Jean Moreno） | https://assetstore.unity.com/packages/vfx/particles/cartoon-fx-remaster-4010 | EULA | $30（打折时 $15） | Shuriken + 自带 Shader | **直接**（Built-in+URP 标兼容，HDRP 不兼容；覆盖 2022.x/Unity6；有评称 URP 版某主 Shader 有小问题） | 5/5，787 评；50+ 特效 | Shader、贴图、发射模板；风格化 |
| 12 | VFX Graph – Mega Pack Vol.3（Gabriel Aguiar） | https://assetstore.unity.com/packages/vfx/particles/vfx-graph-mega-pack-vol-3-223284 | EULA | 未核实 | VFX Graph + Shader Graph | **直接**（页标 2022.3.62f2，URP/HDRP） | 评论称约 54 个特效、质量高、售后好 | 球爆、火焰喷射、电、护盾；整体模板 |
| 13 | VFX Graph – Mega Pack Vol.1 | https://www.gabrielaguiarprod.com/product-page/unity-vfx-graph-mega-pack-v1 | EULA（经 Asset Store）；官网/Patreon 渠道**许可条款未核实** | 未核实 | VFX Graph | 提供 URP/HDRP 版（含 2021/2022） | 风格化：火、烟、龙卷、陨石、冰 | 整体模板 |
| 14 | UNI VFX: Realistic Explosions, Fire & Smoke | https://assetstore.unity.com/packages/vfx/particles/fire-explosions/uni-vfx-realistic-explosions-fire-smoke-for-visual-effect-graph-277484 | EULA | $23.99 | VFX Graph + 自制 uber Shader Graph | **直接**（URP/HDRP；Built-in 不兼容；2022.3.16f1） | 仅 7 评，评论称写实火焰最佳；无魔法类 | 写实火/爆炸模板、Uber Shader |
| 15 | Pack Stylized Projectiles VFX | https://assetstore.unity.com/packages/vfx/particles/pack-stylized-projectiles-vfx-302812 | EULA | 未核实 | 未核实 | **直接**（2022.3.43f1，Built-in/URP/HDRP） | 未核实评分 | 投射物模板 |
| 16 | VFX URP – Fire Package（Wallcoeur） | https://assetstore.unity.com/packages/vfx/particles/fire-explosions/vfx-urp-fire-package-305098 | EULA | 未核实 | 未核实 | **直接**（2022.3.20f1，Built-in/URP） | 风格化、偏移动端 | 火焰模板 |
| 17 | RPG VFX Bundle（Hovl Studio） | https://assetstore.unity.com/packages/vfx/particles/spells/rpg-vfx-bundle-133704 | EULA | $48 | Shuriken（Built-in 需 Shader Graph） | **直接**（BiRP/URP/HDRP） | 52 评（均分未核实） | 魔法/技能模板 |
| 18 | POLYGON Particle FX Pack（Synty） | https://syntystore.com/products/polygon-particle-fx-pack | Synty 自有 One-Time Purchase Licence（https://syntystore.com/pages/one-time-purchase-licence ，**条款未读，需核对**） | 未核实 | Shuriken→Shader Graph | v1.4.0 起 2022.3+ URP 可用 | 低多边形风格，与写实/高品质火球契约风格不符 | 仅作风格补充 |

### D. 2D / 贴图型
| # | 名称 | 链接 | 许可 | 价格 | 技术 | URP | 质量依据 | 可拆零件 |
|---|---|---|---|---|---|---|---|---|
| 19 | RPG VFX Sprite Sheet Collection（Eric VFX Studio） | https://assetstore.unity.com/packages/vfx/rpg-vfx-sprite-sheet-collection-slash-hit-exp-magic-circle-389428 | EULA | 未核实 | Spritesheet（砍击/受击/爆炸/魔法阵） | **直接**（2022.3.45f1，Built-in/URP） | 评分未核实 | 贴图、2D 整体模板 |
| 20 | Stylized VFX Impact & Explosion Pack – 20 Effects (URP 2D & 3D)（Captivest） | https://assetstore.unity.com/packages/vfx/stylized-vfx-impact-explosion-pack-20-effects-for-unity-urp-2d-3-318611 | EULA | 未核实 | 未核实 | **仅 URP**（2D+3D），2026-03 更新 | 评分未核实 | 2D/3D 打击模板 |
| 21 | 2D Explosion URP（CartoonVFX9x） | https://assetstore.unity.com/packages/vfx/particles/fire-explosions/2d-explosion-urp-249785 | EULA | 未核实 | Shader Graph | URP（测试版本 2020.3.36f1，**2022.3 需实测**） | 未核实 | 2D 爆炸 |
| 22 | Unique Projectiles Vol.1~5 / Mega Pack（Gabriel Aguiar） | https://assetstore.unity.com/packages/vfx/particles/unique-projectiles-vol-1-124214 | EULA | Vol.1 $20；Vol.5 $20；Mega Pack Vol.1 $80 | 未核实 | **每个版本需看页面**（早期版本可能仅 Built-in） | 投射物专精，与火球项目相关 | 投射物模板 |

### E. CC0 / 开源 / 第三方（非商店）
| # | 名称 | 链接 | 许可 | 价格 | 技术 | URP | 说明 |
|---|---|---|---|---|---|---|---|
| 23 | Kenney Particle Pack | https://kenney.nl/assets/particle-pack | **CC0** | 免费 | 80 张 512×512 精灵 + Unity 包示例（火、烟、魔法、火花、电） | 贴图 **直接**；示例包可能是旧管线，需转换 | 有评论称 PNG 可能不带透明通道，需自查；拆单精灵，需自拼 flipbook |
| 24 | Kenney Smoke Particles | https://kenney.nl/assets/smoke-particles | **CC0** | 免费 | 70 张烟/爆炸/闪光精灵 | 贴图 **直接** | 需自拼 flipbook |
| 25 | Brackeys VFX Bundle | https://brackeysgames.itch.io/brackeys-vfx-bundle | **CC0**（页面声明，汇总 Kenney/Picster/Thomas Iché/CodeManu） | 免费 | 粒子贴图、flipbook、spritesheet | 贴图 **直接** | 体积烟/火/爆炸 flipbook 的最佳 CC0 入口（EasyVFX PR #17 亦如此评价：https://github.com/VuxSussy/EasyVFX/pull/17 ） |
| 26 | Effekseer 官方样例效果 | https://effekseer.github.io/en/contribute.html | **几乎全部 CC0**（官页）；少量 "Sample Effects (Old)" 有旧许可，仅在 Effekseer 中播放可用；工具本体 MIT（https://github.com/effekseer/Effekseer ） | 免费 | Effekseer 格式 | **需转换成本高**：需装 EffekseerForUnity（支持 URP/HDRP，1.50 起；https://effekseer.github.io/Help_Unity/en/history.html ），特效在 Effekseer 渲染器内，不是 Unity 粒子系统，**不能拆成 Unity 粒子零件**；与本项目"换零件调参数"的 Shuriken/VFX Graph 路线脱节 | 仅可在整体播放时使用；2022.3 + URP 14 具体版本兼容**未核实** |
| 27 | keijiro 的 VFX Graph 仓库（VfxPyro、VfxGraphAssets、DofVfxSamples、Smrvfx 等） | https://github.com/keijiro/VfxPyro 、https://github.com/keijiro/VfxGraphAssets | **Unlicense**（搜索摘要；各仓库需逐个看 LICENSE） | 免费 | VFX Graph | 多为 HDRP/老版本工程，**需转换**（未核实 2022.3 URP 可用性） | 适合学参数结构与 Graph 拆解，不是成品火球 |
| 28 | Pixel Dreamer "12 Free VFX Textures" | https://pixeldreamerstudio.itch.io/12-free-vfx-textures | "个人和商用免费"，**非 CC0，细则未核实** | 免费 | 噪声/遮罩/8×8 flipbook | 贴图 **直接** | 火/爆炸 flipbook 只在付费版 |
| 29 | Eric VFX Studio 免费包（Free Game VFX Collection URP 等） | https://ericvfxstudio.com/free-unity-vfx-assets/ | **未核实**（官网条款未读） | 免费 | Shuriken/Shader Graph | URP 版 | 许可不明前按"不可用"处理 |
| 30 | OpenGameArt "cc0 special effects" | https://opengameart.org/content/cc0-special-effects | CC0（该合集）；**OGA 通用 VFX 合集内个别条目非 CC0，逐条核对** | 免费 | 动画精灵 | 贴图 **直接** | 画质一般 |

> 条数共 30，已满足 15~30。其中 #3、#5、#26 是"为什么不推荐/需转换"的参照项。

## 三、首批建议

### 免费 5 个（按顺序）
1. **#25 Brackeys VFX Bundle（CC0）**：最干净的 flipbook/噪声贴图来源，直接服务"换贴图"。
2. **#1 Unity Particle Pack**：官方、2022.3 URP 明确兼容、含火/爆炸/魔法发射模板和 Shader。**务必先在空工程导入。**
3. **#2 VFX Graph Additions**：自带 CC0 贴图集和 flipbook Shader Graph/helper，与沙盒工程的 VFX Graph 路线一致，且官方许可明确。
4. **#8 SOLODREAM 免费火球包**：与现有火球契约最贴近，VFX Graph 实现可直接拆参数；先在沙盒实测 URP 14。
5. **#6 Magic Effects FREE（Hovl）**：5/5 口碑，URP 标兼容，作为魔法类参考模板。
> 备选：#23/#24 Kenney（CC0，补烟与精灵贴图）。

### 付费 5 个
1. **#11 Cartoon FX Remaster（$30）**：787 条 5/5，URP 明确支持；风格化特效里最成熟的拆零件对象。
2. **#12 VFX Graph Mega Pack Vol.3**：标注 2022.3.62f2 URP，与本工程版本一致，火球/球爆/电类可整体借用。
3. **#14 UNI VFX（$23.99）**：写实火焰/爆炸，若项目取向偏写实（火球契约含 HDR/whitehot 等判据）更合适；仅 7 评，购买前看示例视频。
4. **#17 RPG VFX Bundle（$48）**：技能类广度大，Shuriken，易拆。
5. **#22 Unique Projectiles（对应版本，约 $20）**：投射物专精，可对照火球项目；买前逐版本确认 URP。

## 四、风险清单
1. **盗版转载站**：unityunreal.com、unityassetcollection.com、gameassetdeals/assetsale 类聚合站（本次搜索中出现多条"free download"）。EULA 不覆盖这些来源，且包体可能被篡改；一律不用，只从 assetstore.unity.com 或作者官方渠道取。
2. **同一作者多渠道许可不同**：Gabriel Aguiar 同时在 Asset Store、Patreon、官网、Fab、Gumroad 销售；Patreon/官网的许可条款**未核实**，用 Asset Store 版以便适用标准 EULA。
3. **再分发**：素材不得进入公开仓库或分享给他人（EULA）。私有仓库团队共享要核对席位。
4. **第三方贴图**：包内贴图可能来自他人（本次未发现具体案例，**未核实**），EULA 由发布者担保；CC0 合集（Brackeys bundle）本身是汇编，来源作者 Kenney/Iché 等已标 CC0，但个别条目仍建议保留来源记录。
5. **许可不明**：Eric VFX Studio 免费包、Pixel Dreamer（"免费商用"但非 CC0）、itch.io 零散 "free for commercial use" 的包——条款未核实前不可用；"CC-BY-SA/GPL/NC"类本次要避开（例：supertask/VFXSample 是 GPL-3.0，https://github.com/supertask/VFXSample ，不用；raubee/VisualFX-Samples 为 MIT，但是 2019 老 VFX Graph 样例，兼容性差）。
6. **管线/版本陷阱**：商店页"URP 兼容"是发布者声明；Particle Pack 导入会覆盖项目设置；Cartoon FX 有评称 URP 主 Shader 小问题；Learning Templates 需 Unity 6；Spaceship/旧 VFX Graph Samples 为 HDRP。**所有候选先在空工程/沙盒副本实测，再进主工程。**
7. **Effekseer**：许可干净（CC0 样例、MIT 工具）但渲染链独立于 Unity 粒子系统，无法"拆零件"，且 Bloom/HDR 与项目现有色调链路的衔接**未核实**。
8. **EULA 原文未直读**：上述 EULA 结论为二手（forum/FAQ 摘要）。建议开工前由 Tony 读一次 https://unity.com/legal/as-terms §2。

## 五、主要证据链接
- EULA/ToS：https://unity.com/legal/as-terms ；FAQ https://assetstore.unity.com/browse/eula-faq ；论坛 https://discussions.unity.com/t/asset-store-eula-issue/495288 、https://discussions.unity.com/t/can-i-edit-and-use-free-assets-in-my-commercial-game/1625095
- Unity Companion License：https://unity.com/legal/licenses/unity-companion-license
- VFX Graph 样例文档：https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@12.0/manual/sample-content.html 、…@17.0/manual/sample-content.html
- Unity 免费 flipbook：https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks
- Kenney：https://kenney.nl/assets/particle-pack ；OGA 镜像 https://opengameart.org/content/particle-pack-80-sprites
- Effekseer 样例：https://effekseer.github.io/en/contribute.html
- 各商店条目链接见表。
