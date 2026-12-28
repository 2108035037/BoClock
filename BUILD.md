# 构建与测试 · Build and test

[返回首页](README.md) · [English overview](README.en.md)

只想使用泊时钟，请下载 [Windows 单文件版](https://github.com/2108035037/BoClock/releases)。以下命令供核对源码和本地构建使用。

## 环境

使用 64 位 Windows 桌面环境，在完整源码目录打开 PowerShell。`build.ps1` 调用 .NET Framework 4.x 的 C# 编译器，默认位置为 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。无需 Visual Studio 或 NuGet 还原。使用 GitHub 源码压缩包时请先完整解压。

Run the commands below in PowerShell from the extracted source directory on 64-bit Windows with the .NET Framework 4.x compiler. The app is a Windows Forms executable. Only the optional video preview needs FFmpeg.

```powershell
.\build.ps1
```

产物为 `泊时钟-Alpha.exe`。发布附件使用英文文件名 `BoClock-Alpha.exe`。构建脚本嵌入 `water.ico`、`Spring.wav`、`Pond.wav`、`Wechat.png`、`Alipay.png`，请保留这五个文件。图标和声音无需另装。校验文件仅对应该次发布的 EXE，自行编译的文件可能有不同的 SHA-256。

## 测试

请在已登录、可交互的 Windows 桌面上运行完整测试。测试期间会短暂出现水滴窗口。窗口隔离和显示刷新率依赖本机桌面环境。

```powershell
.\build.ps1 -Test -Sweep -Frames -BreakTest
.\VerifyQR.ps1
```

| 选项或脚本 | 检查内容 |
| --- | --- |
| `-Test` | 计时、贴边、摇散、渲染、托盘和作者面板，生成测试截图和 `checks.log` |
| `-Sweep` | 在不同帧间隔和缩放比例下模拟 240 组碰撞或摇散，生成 `sweep.txt` |
| `-Frames` | 记录各阶段的界面更新间隔，生成 `Alpha-frames.txt`。数据反映程序更新频率 |
| `-BreakTest` | 通过模拟指针和静音提醒，检查阶段切换、休息滴水和落地行为，生成 `break-check.txt` |
| `.\VerifyQR.ps1` | 先运行 `-Test`，再检查 100% 和 150% 缩放时普通与放大视图的图案和白边。仅检查图像，不发起支付 |
| `.\VerifyQR.ps1 -SourcesOnly` | 只检查两张源图的定位，无需预先生成截图 |

Run the full suite on an interactive desktop. Run `-Test` before `VerifyQR.ps1`. Use `-SourcesOnly` to inspect just the input images. No payment is made.

如需生成演示视频，请先将 `ffmpeg.exe` 加入 PATH，再运行 `.\build.ps1 -Preview`。生成的 `Preview.mp4` 用合成背景演示两次切换，省去了中间的等待时间。

## 源码导航

| 文件 | 功能 |
| --- | --- |
| `App.cs`、`FramePump.cs` | 倒计时、窗口、输入和帧调度 |
| `Glass.cs`、`Rendering.cs` | 局部桌面采样、玻璃效果和绘制 |
| `Motion.cs`、`Splash.cs`、`Drips.cs` | 抛掷、飞溅、聚合与休息时滴水 |
| `Menu.cs`、`Author.cs` | 托盘菜单、联系作者和自愿赞赏 |
| `Tests.cs`、`AuthorTests.cs`、`Sim.cs`、`FrameProbe.cs`、`BreakProbe.cs` | 功能、物理与显示测试 |
| `Preview.cs`、`IconMaker.cs` | 演示视频与图标工具 |
