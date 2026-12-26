$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $compiler="$framework\csc.exe"
    New-Item -ItemType Directory -Path build -Force | Out-Null
    $common=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/r:System.ServiceProcess.dll',
        '/resource:third_party\LpcACPIEC.bin,LpcACPIEC.bin','/resource:third_party\AMDFamily17.bin,AMDFamily17.bin','src\Hardware.cs')
    $ui=@("/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\PresentationFramework.dll",
        "/r:$framework\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/resource:src\Panel.xaml,Panel.xaml',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','src\Options.cs','src\Features.cs','src\Tray.cs','src\Control.cs','src\Program.cs')
    & $compiler /target:exe /main:Pavilion.Tests /out:build\Tests.exe @common @ui src\Tests.cs
    if($LASTEXITCODE -ne 0) {throw 'Test build failed'}
    & "$PSScriptRoot\build\Tests.exe"
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
    & $compiler /target:winexe /win32icon:build\app.ico /win32manifest:src\app.manifest /out:PavilionFan.exe @common @ui
    if($LASTEXITCODE -ne 0){throw 'Build failed'}
} finally {Pop-Location}

