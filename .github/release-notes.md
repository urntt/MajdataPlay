基于 [MajdataPlay](https://github.com/LingFeng-bbben/MajdataPlay) 的 Fork，新增**下落式玩法**（音符沿 8 条轨道落到判定线）和**横屏模式**。新增内容的完整说明见仓库首页 README。

## 本版更新

**内置的 URC 更新到最新（da34235）**
- 修复：由街机谱转来的谱面（时长按秒写，BPM 在 88.8、38.8 这类小数之间变化）导出或分享成 `.pez` 后，Phira 拒绝导入，报 `invalid value: integer …, expected u32`。
- 原因：`.pez` 里的拍用 32 位分数写，这类谱面有少数时刻精确写出来需要更大的数。
- 现在这些时刻取到最近的 1/1920 拍，误差不超过 1/3840 拍，60 BPM 以上不到 0.3 毫秒。其他时刻和 BPM 都不动。
- 从 `.pez` 导入不受影响。

转换结果已经在电脑上和 URC 命令行逐字节比对过，包括在游戏用的 Jint 解释器里运行的结果，但没有在 Unity 或真机上运行过。请用之前 Phira 导入失败的那张谱面试一下：导出成 `.pez` 后，在 Phira 里能否导入、能否正常游玩。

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
