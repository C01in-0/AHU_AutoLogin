$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $framework = [Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()
    $compiler = Join-Path $framework 'csc.exe'
    $refs = @('/nologo','/optimize+','/codepage:65001',"/lib:$($framework)WPF",
        '/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,Microsoft.CSharp.dll',
        '/resource:ui\Main.xaml,Main.xaml','/resource:ui\ahu.png,ahu.png')
    New-Item -ItemType Directory -Force -Path 'build','dist' | Out-Null
    & $compiler @refs /target:winexe /win32icon:ui\AutoLogin.ico /win32manifest:ui\setup.manifest /out:dist\AutoLogin.exe ui\Setup.cs
    if ($LASTEXITCODE) { throw 'Setup build failed' }
    & $compiler @refs /target:exe /main:Check /out:build\Check.exe ui\Setup.cs tests\Check.cs
    if ($LASTEXITCODE) { throw 'UI test build failed' }
    & .\build\Check.exe
    if ($LASTEXITCODE) { throw 'UI checks failed' }
} finally { Pop-Location }
