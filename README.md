<h1 align="center">泊时钟 · BoClock</h1>

<p align="center">一颗会躲到屏幕边缘的 Windows 番茄钟。想看时间，把鼠标移过去就好。</p>

<p align="center">
  <a href="https://github.com/2108035037/BoClock/releases/download/v0.1.0-alpha.1/BoClock-Alpha.exe"><strong>下载 Windows 版 · Alpha</strong></a> ·
  <a href="https://github.com/2108035037/BoClock/releases">所有版本</a> ·
  <a href="README.en.md">English</a> ·
  <a href="https://github.com/2108035037/BoClock/issues">反馈问题</a>
</p>

<p align="center">
  <img src="BoClockLoop.gif" width="432" alt="按住水滴来回摇晃，它散成小水珠，落到底边后重新聚合成时钟">
  <br>
  <em>按住水滴晃几下。等它重新聚拢，倒计时还在继续。</em>
</p>

## 开始第一轮专注

在 [Releases](https://github.com/2108035037/BoClock/releases/tag/v0.1.0-alpha.1) 的 **Assets** 下下载 **`BoClock-Alpha.exe`**，按下方说明核对 SHA-256 后双击运行，无需安装。`Source code` 是源码压缩包。程序使用 Windows 桌面环境和 .NET Framework 4.x，界面为简体中文。

1. 首次打开时，在主屏右上角找到水滴。点 **▶** 开始专注，默认 **25 分钟专注、5 分钟休息**，到点后自动切换。两种水声分别提示休息和下一轮专注。
2. 计时开始后水滴会收起来。把鼠标移回它停靠的屏幕边缘，或单击系统托盘里的水滴图标，就能看到剩余时间。
3. 想改时长，点水滴上缘的**白色短弧**。上排调专注（1–180 分钟），下排调休息（1–60 分钟），点 **✓** 保存。中途修改会保留当前剩余时间，想立刻按新时长开始，点 **■** 重置，再点 **▶**。

## 试试这些操作

| 想做什么 | 怎么做 |
| --- | --- |
| 暂停、继续或重置 | 点暂停键或 ▶，点 ■ 会回到一轮新的专注 |
| 换个停靠位置 | 拖到屏幕任意一边再松手。在屏幕中间松手，水滴会落下 |
| 看水珠滴落 | 休息时，把鼠标停在左边、右边或顶边展开的水滴上。停在底边不会滴水 |
| 找回水滴 | 右键托盘水滴，选「找回水滴」，它会回到主屏右上角 |
| 截图里看不到水滴 | 右键托盘水滴，开启「截图录屏兼容」。水滴的玻璃折射会随之关闭 |
| 退出或换版本 | 等这一轮结束，右键托盘水滴选「退出泊时钟」，再打开新版本 |

<details>
<summary>查看水滴高光和托盘菜单</summary>

<p align="center">
  <img src="docs/clock.png" width="480" alt="水滴上缘的白色短弧是设置入口">
  <img src="docs/tray.png" width="360" alt="右键托盘菜单，可找回水滴、切换截图录屏兼容、联系作者或退出">
</p>

</details>

## 下载校验与隐私

这个 Alpha 版本尚未进行数字签名。请从上方发布页下载，在下载目录打开 PowerShell，运行下面的命令，将结果与同一版本的 [SHA256SUMS.txt](https://github.com/2108035037/BoClock/releases/download/v0.1.0-alpha.1/SHA256SUMS.txt) 比对。若不一致，请勿运行。

```powershell
Get-FileHash .\BoClock-Alpha.exe -Algorithm SHA256
```

- **本地设置**保存在 `%LOCALAPPDATA%\LittlePomodoro\settings.txt`，包括专注和休息时长、停靠边和位置。退出后不会恢复上次的倒计时。
- **玻璃效果**会读取窗口附近的桌面像素，在内存中处理。程序不保存或上传桌面图像。开启截图录屏兼容后，水滴停止采样，打开托盘菜单或作者面板时仍会读取局部背景。
- **问题反馈**请附上 Windows 版本、显示缩放比例和复现步骤。上传截图前，请先遮住个人信息。

## 源码与授权

[构建和测试说明](BUILD.md) · [提交问题](https://github.com/2108035037/BoClock/issues/new)

© 2026 Broken Motto。源码公开可查，暂未采用开源许可证。除适用法律及 [GitHub 服务条款](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service) 允许的范围外，如需改编、再分发、商用或单独使用项目素材，请先联系作者取得授权。

## 联系作者

[Broken Motto](https://github.com/2108035037) · [2108035037@qq.com](mailto:2108035037@qq.com)

右键托盘图标，在「联系作者」里可复制各平台账号。旁边的「赞赏作者」完全自愿，不影响计时功能。「我已赞赏」只播放本地致谢动画，程序不会查询或确认到账。

> 因为我的存在而让他人感到美好。
