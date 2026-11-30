基于 [MajdataPlay](https://github.com/LingFeng-bbben/MajdataPlay) 的 Fork，新增**下落式玩法**（音符沿 8 条轨道落到判定线）和**横屏模式**。新增内容的完整说明见仓库首页 README。

## 本版更新

**下落式：从暂停菜单离开时，暂停界面不再盖在加载界面上**
- 以前在暂停菜单点“重开”，暂停界面会叠在重新加载的加载界面上，多停留一会才消失。点“练习”“退出”也一样。
- 现在点下按钮后，菜单立刻收起，黑色遮罩随转场淡出。
- 此时不能进练习的话，菜单会留在原地，可以继续点别的按钮。以前这种情况菜单会卡住。

上一版的恢复倒计时回放也包含在内：继续后的 3 秒倒计时会回放暂停前 3 秒，倒计时结束时接回暂停处。

这些改动只做了代码检查，没有在 Unity 或真机上运行过。请看看：
- 暂停后点“重开”“练习”“退出”时，暂停界面是否还会叠在加载界面上；
- 触摸式样式下点“重开”时，带曲绘的加载界面是否正常。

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
