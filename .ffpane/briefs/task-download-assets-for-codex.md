# 下载任务：首批免费特效素材（给 Codex 用浏览器执行）

> 交给 Codex 的作业。目标只有一件事：**把下面 4 个包下载到指定目录**。不要导入 Unity、不要解压到项目里、不要执行包里任何脚本。
>
> 项目根：`D:\WorkWork\Assist\image_to_smart`

## 0. 先读这几条硬规矩

1. **只从官方渠道取包**：`assetstore.unity.com` 或 `brackeysgames.itch.io` 或 `kenney.nl`。
   - **禁止**：unityunreal.com、unityassetcollection.com、gameassetdeals、assetsale 等聚合/转载站。这些是盗版转载，许可无效，包体可能被篡改。
2. **账号密码由用户本人输入**。你负责打开页面、点按钮、找下载位置；需要登录时停下来让用户操作，不要代填密码、不要请求凭据。
3. **只下载，不导入**。Asset Store 页面上的 "Import" / "Download and Import" 一律不点（导入会覆盖项目设置）。只点下载按钮。
4. **不改项目文件**。只往下面指定的两个目录放文件。
5. 遇到"该包已下架 / 需要新版 Unity / 页面结构看不懂"，不要猜，记录下来最后一起回报。

## 1. 必下的 4 个包

### ① Unity Particle Pack（Starter Assets）— 免费
- 链接：https://assetstore.unity.com/packages/vfx/particles/particle-pack-starter-assets-127325
- 许可：Unity Asset Store EULA
- 操作：打开链接 → 登录（用户操作）→ `Add to My Assets` → 下载
- **⚠️ 这个包导入会覆盖 ProjectSettings（Input / Gravity 等）**。所以：**只下载，绝对不要 Import**。下载完记录文件名即可。
- 目标位置：`%APPDATA%\Unity\Asset Store-5.x\`（见第 3 节）

### ② SOLODREAM — [Free] VFX Particles: Fireball Pack — 免费
- 链接：https://assetstore.unity.com/packages/vfx/particles/fire-explosions/free-asset-vfx-particles-fireball-pack-263814
- 许可：Unity Asset Store EULA
- 操作：同上。这个包和项目现有火球契约最贴近，优先保证下到。
- 目标位置：同上

### ③ Hovl Studio — Magic Effects FREE — 免费
- 链接：https://assetstore.unity.com/packages/vfx/particles/spells/magic-effects-free-247933
- 许可：Unity Asset Store EULA
- 操作：同上。下载后**不要导入**（有评论称导入后材质变粉，需转换，这个交给执行窗口在副本里做）。
- 目标位置：同上

### ④ Brackeys VFX Bundle — CC0
- 链接：https://brackeysgames.itch.io/brackeys-vfx-bundle
- 许可：CC0（页面声明，汇总 Kenney / Picster / Thomas Iché / CodeManu）
- 操作：itch.io 页面 → `Download` / `Download Now` → 若出现"Support the developer / No thanks, just take me to the downloads"，点免费下载那条。
- **注意**：itch.io 的 zip 必须解压后才能用；本项目要求**先解压到一个全新的空目录**检查内容，不要直接解压进项目。
- 目标位置：下载到的 zip 原样放进 `D:\WorkWork\Assist\image_to_smart\_asset_inbox\brackeys\`

## 2. 不用下的（说明）

- **VFX Graph Additions**：不是独立下载包，它是 Unity 包自带样例，由执行窗口从 PackageCache 复制，不需要你操作。
- 付费包（Cartoon FX Remaster $30、VFX Graph Mega Pack Vol.3 等）：本批不买，等免费链路验证完再定。

## 3. 下载到哪里

### Asset Store 的三个包（① ② ③）
Unity Asset Store 的下载缓存固定在：
```
C:\Users\admin\AppData\Roaming\Unity\Asset Store-5.x\
```
里面会按发布者建子目录，例如：
```
Asset Store-5.x\Unity Technologies\...\Particle Pack.unitypackage
Asset Store-5.x\SOLODREAM\...\....unitypackage
Asset Store-5.x\Hovl Studio\...\....unitypackage
```

**下载方式二选一：**
- **方式 A（网页点下载）**：在 Asset Store 页面点 `Download`，浏览器会尝试拉起 Unity Hub / Unity 编辑器来下载。如果拉起了，等它下载完。
- **方式 B（Unity 内下载，推荐）**：如果方式 A 没反应，让用户打开 Unity 编辑器（工程无关）→ `Window` → `Package Manager` → 左上角下拉选 `My Assets` → 搜索包名 → 点 `Download`。**不要点 Import**。

下载完成后，用文件管理器到上面的缓存目录确认 `.unitypackage` 文件存在，记录**文件名 + 完整路径 + 大小**。

### Brackeys（④）
- zip 下载后移动到：`D:\WorkWork\Assist\image_to_smart\_asset_inbox\brackeys\`
- 如果浏览器默认下到 `Downloads`，复制过去即可，不要解压进项目目录。

## 4. 交付回报（按这个格式，一条都不要少）

每个包一行：

```
① Particle Pack
   状态：成功 / 失败（原因）
   文件：<完整路径>
   大小：<MB>
   备注：<是否需要用户额外操作>

② SOLODREAM Fireball Pack
   ...

③ Hovl Magic Effects FREE
   ...

④ Brackeys VFX Bundle
   文件：D:\WorkWork\Assist\image_to_smart\_asset_inbox\brackeys\<文件名>.zip
   大小：<MB>
```

最后补三行：
- 有没有遇到需要用户登录/授权的卡点，卡在哪一步；
- 有没有包已下架或链接失效；
- 缓存目录里除了这 3 个包，是否还有之前下过的 hun0fx / Vefects（如果有，列出路径，执行窗口会一并核对）。

## 5. 不要做的事（再强调一次）

- ❌ 不 Import 任何包到任何工程
- ❌ 不解压 zip 到项目目录
- ❌ 不运行包内 `.bat` / `.exe` / `.sh` 脚本
- ❌ 不改 `vfx-lab/`、`vfx-lab-assets/` 里的任何文件（这两个目录由另一个执行窗口负责）
- ❌ 不把素材上传到任何网站或仓库
