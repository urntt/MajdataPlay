基于 [MajdataPlay](https://github.com/LingFeng-bbben/MajdataPlay) 的 Fork，新增**下落式玩法**（音符沿 8 条轨道落到判定线）和**横屏模式**。新增内容的完整说明见仓库首页 README。

## 本版更新

**下落式：继续后的倒计时会回放暂停前 3 秒**
- 暂停后点“继续”，3 秒倒计时里音乐倒回 3 秒播放，还没打的音符从上方落下。
- 倒计时结束时，音符正好回到暂停时的位置，接着正常游玩，音乐不会跳。
- 回放期间不判定：点屏幕不算，也不会有 Miss。暂停前已经打掉的音符不再出现。
- 倒计时时遮罩会淡掉，数字变成半透明，方便看清音符。
- 刚开始几秒就暂停的话，先静止一会，再从音乐开头回放，倒计时仍是 3 秒。
- 倒计时中切到后台，会回到暂停菜单；再点继续，会重新回放。

这些改动只做了代码检查，没有在 Unity 或真机上运行过。请重点看看：
- 暂停、继续后，倒计时结束时音符的位置是否和暂停时一致，接着打的判定是否准确；
- 有 Hold、Slide、Touch 进行中时暂停，回放和接回是否正常；
- 回放时音符从顶部出现的样子是否自然。

## 下载

| 文件 | 适用 |
|---|---|
| `MajdataPlay-*-unsigned.ipa` | iPhone / iPad，未签名，用 Sideloadly 等工具以自己的 Apple ID 签名安装 |
| `MajdataPlay-*.apk` | Android，直接安装 |

## 安装

### iOS / iPadOS
1. 安装 [Sideloadly](https://sideloadly.io/)，用数据线连接设备。
2. 把 ipa 拖进 Sideloadly，填写 Apple ID 后点 Start。
3. 第一次安装后：设置 → 隐私与安全性 → 开启开发者模式；设置 → 通用 → VPN 与设备管理 → 信任你的 Apple ID。
4. 免费 Apple ID 签名的 App 7 天后失效，到期前重新安装一次即可，数据保留。

详细步骤见 [Tools/iOS/README.md](https://github.com/urntt/MajdataPlay/blob/feature/landscape-falling-mode/Tools/iOS/README.md)。

### Android
- 包名为 `com.urntt.majdataplay`，可与官方版同时安装。
- 谱面目录与官方版相同：`/sdcard/Documents/MajdataPlay`（第一次启动时需允许存储权限）。
- 如果这次的签名与之前装的不同，覆盖安装会失败，先卸载旧版再安装。

## 怎么开下落式

设置 → 下落式 → 游玩模式，选“下落式”。下落式的设置在“下落式”分类里，随设置保存；Break转Flick、星星尾转Flick、Touch转Tap 在“Mod”分类里。横屏在“渲染设定 → 画面方向”。
