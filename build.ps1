param([switch]$Test,[switch]$Frames,[switch]$Sweep,[switch]$BreakTest,[switch]$Preview)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
 throw "This build requires the .NET Framework 4.x C# compiler on 64-bit Windows: $csc"
}
foreach ($asset in 'water.ico','Spring.wav','Pond.wav','Wechat.png','Alipay.png') {
 if (-not (Test-Path -LiteralPath $asset -PathType Leaf)) {
  throw "Missing build resource: $asset. Extract the complete source tree before building."
 }
}
$src=@("App.cs","FramePump.cs","Glass.cs","Rendering.cs","Motion.cs","Splash.cs","Menu.cs","Author.cs","Drips.cs")
function Build-Clock([string]$exe,[string[]]$extra){
 # CS1607 covers our deliberate nonnumeric Windows FileVersion string.
 & $csc /nologo /codepage:65001 /nowarn:1607 /target:winexe /optimize+ /win32icon:water.ico /resource:Spring.wav,Spring.wav /resource:Pond.wav,Pond.wav /resource:Wechat.png,Wechat.png /resource:Alipay.png,Alipay.png "/out:$exe" @src @extra
 if($LASTEXITCODE){throw "Compile failed ($exe)"}
}
function Invoke-ClockCheck([string]$file,[string]$params,[string]$log){
 $p=Start-Process -FilePath $file -ArgumentList $params -WindowStyle Hidden -Wait -PassThru
 Get-Content $log
 if($p.ExitCode){throw "Test failed ($file)"}
}
Build-Clock '泊时钟-Alpha.exe' @()
if($Test){
 Build-Clock 'Check.exe' @('/define:CHECKS','Tests.cs','AuthorTests.cs')
 Invoke-ClockCheck '.\Check.exe' '--test' 'checks.log'
}
if($Sweep){
 Build-Clock 'Physics.exe' @('/main:Sim','/define:PHYSICS_ONLY','Tests.cs','AuthorTests.cs','Sim.cs')
 Invoke-ClockCheck '.\Physics.exe' '--sweep' 'sweep.txt'
}
if($Frames){
 Build-Clock 'Frames.exe' @('/main:Probe','Tests.cs','AuthorTests.cs','FrameProbe.cs')
 Invoke-ClockCheck '.\Frames.exe' 'Alpha-frames.txt' 'Alpha-frames.txt'
}
if($BreakTest){
 Build-Clock 'BreakCheck.exe' @('/main:BreakProbe','/define:BREAK_PROBE','Tests.cs','AuthorTests.cs','BreakProbe.cs')
 Invoke-ClockCheck '.\BreakCheck.exe' '--break-check' 'break-check.txt'
}

if ($Preview) {
 Build-Clock 'Preview.exe' @('/main:Preview','Preview.cs')
 $p=Start-Process -FilePath '.\Preview.exe' -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode){ Get-Content 'preview-error.log'; throw 'Could not render preview' }
}
