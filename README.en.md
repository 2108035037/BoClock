<h1 align="center">BoClock · 泊时钟</h1>

<p align="center">A Pomodoro timer for Windows that slips off the edge of your screen. Hover there to check the time.</p>

<p align="center">
  <a href="https://github.com/2108035037/BoClock/releases/download/v0.1.0-alpha.1/BoClock-Alpha.exe"><strong>Download for Windows · Alpha</strong></a> ·
  <a href="https://github.com/2108035037/BoClock/releases">Releases</a> ·
  <a href="README.md">简体中文</a> ·
  <a href="https://github.com/2108035037/BoClock/issues">Report an issue</a>
</p>

<p align="center">
  <img src="BoClockLoop.gif" width="432" alt="The timer breaks into droplets when shaken and comes back together at the bottom of the screen">
  <br>
  <em>Give it a shake. The timer keeps running while the droplets find each other again.</em>
</p>

## Start a session

Download **`BoClock-Alpha.exe`** under **Assets** on the [release page](https://github.com/2108035037/BoClock/releases/tag/v0.1.0-alpha.1). Verify the SHA-256 hash below, then run the file on a Windows desktop with .NET Framework 4.x. The app uses **Simplified Chinese**. The `Source code` archives are for developers.

1. Find the droplet at the top right of your main screen. Click **▶** to start. BoClock alternates between **25 minutes of focus and a 5-minute break**, with a different water sound for each transition.
2. As the timer tucks away, move the pointer back to its spot on the screen edge or click the droplet in the system tray to check the time.
3. Click the **short white arc near the top of the droplet**. The top row sets focus time (1–180 minutes), the bottom row sets break time (1–60 minutes). Click **✓** to save. Edits preserve the current countdown. To start fresh with the new settings, click **■**, then **▶**.

## Controls

| Action | How |
| --- | --- |
| Pause or resume | Click the pause icon or ▶. Click ■ to reset to the start of a focus session. |
| Move the timer | Drag it to any edge. Release it away from an edge to watch it fall. |
| Watch it drip | During a break, hover over the droplet on the left, right or top edge. |
| Bring it back | Right-click the tray icon and choose **找回水滴** to return it to the top right of the primary screen. |
| Include the timer in recordings | Enable **截图录屏兼容** in the tray menu. This turns off refraction on the droplets. |
| Quit or upgrade | Choose **退出泊时钟** in the tray menu before opening another version. |

<details>
<summary>See the settings highlight and tray menu</summary>

<p align="center">
  <img src="docs/clock.png" width="480" alt="The white arc on the droplet opens settings">
  <img src="docs/tray.png" width="360" alt="The Chinese tray menu with the recording compatibility switch">
</p>

</details>

## Download verification and privacy

This Alpha build is unsigned. In PowerShell, open the download folder and compare the following result with [SHA256SUMS.txt](https://github.com/2108035037/BoClock/releases/download/v0.1.0-alpha.1/SHA256SUMS.txt) from the same release. If the hashes differ, do not run the file.

```powershell
Get-FileHash .\BoClock-Alpha.exe -Algorithm SHA256
```

BoClock saves the two durations, docking edge and position in `%LOCALAPPDATA%\LittlePomodoro\settings.txt`. Exiting ends the current countdown.

For the glass effect, BoClock samples nearby desktop pixels in memory. It does not save or upload screen images. Recording compatibility disables sampling by the droplets. The tray menu and author panels still sample the local background when opened.

When [reporting an issue](https://github.com/2108035037/BoClock/issues/new), include the Windows version, display scaling and steps to reproduce. Redact personal information from screenshots.

## Source and permissions

[Build and test instructions](BUILD.md)

© 2026 Broken Motto. The source is public. No open-source license has been granted. Beyond what applicable law and the [GitHub Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service) allow, please obtain permission before adapting, redistributing or commercially using the project, or reusing its assets.

## Contact

[Broken Motto](https://github.com/2108035037) · [2108035037@qq.com](mailto:2108035037@qq.com)

Right-click the tray icon and select **联系作者** to copy a contact. **赞赏作者** is optional and has no effect on the timer. **我已赞赏** plays a local thank-you animation. BoClock does not check or confirm payments.

> 因为我的存在而让他人感到美好。
