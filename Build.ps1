$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path $compiler)) { throw '.NET Framework compiler was not found.' }
$refs = @('System.dll','System.Core.dll','System.Web.Extensions.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Runtime.Serialization.dll','System.Xml.dll','System.Xml.Linq.dll','System.Management.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll')
New-Item -ItemType Directory -Force -Path 'build-output' | Out-Null
$arguments = @('/nologo','/target:winexe','/optimize+','/utf8output','/codepage:65001','/out:build-output\迟德宝桌面.exe','/main:FourScenes.Scenes','/r:Microsoft.CSharp.dll','/win32manifest:src\app.manifest')
foreach ($ref in $refs) { $arguments += ('/reference:' + (Join-Path $framework $ref)) }
foreach ($ref in @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','System.Xaml.dll','UIAutomationClient.dll','UIAutomationTypes.dll')) {
    $path = Join-Path $framework ('WPF\' + $ref)
    if (-not (Test-Path $path)) { $path = Join-Path $framework $ref }
    $arguments += ('/reference:' + $path)
}
$arguments += '/link:verification\build-refs\Interop.UIAutomationClient.dll'
$arguments += '/resource:src\MediaBridge.ps1,GlassBoard.MediaBridge.ps1'
$arguments += '/resource:src\NativeMediaBridge.ps1,GlassBoard.NativeMediaBridge.ps1'
$arguments += '/resource:src\SystemControl.ps1,GlassBoard.SystemControl.ps1'
$arguments += @(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$arguments += @('GlassScenes.cs','VideoPanel.cs','VideoImport.cs','SceneLink.cs','MpvSound.cs','SceneTransition.cs')
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw '构建失败。请检查上面的编译器信息。' }
$run = Join-Path $PSScriptRoot 'build-output'
New-Item -ItemType Directory -Path "$run\lib","$run\tools" -Force | Out-Null
Copy-Item -LiteralPath 'lib\NPSMLib.dll' -Destination "$run\lib" -Force
Copy-Item -LiteralPath 'LICENSE','THIRD_PARTY_NOTICES.md','QUICKSTART.md','迟德宝桌面.exe.config' -Destination $run -Force
foreach ($vendor in @('NPSMLib','now-playing-service')) {
    $destination = Join-Path $run "vendor\$vendor"
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item -LiteralPath "vendor\$vendor\LICENSE" -Destination $destination -Force
}
Write-Output "构建完成，输出目录为 $run"
