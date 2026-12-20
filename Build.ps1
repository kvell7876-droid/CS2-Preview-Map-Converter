$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\Icon.ps1
$framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$opts=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/resource:Window.xaml,Window.xaml','/resource:logo.png,logo.png','/win32icon:logo.ico',"/r:$framework\WPF\PresentationFramework.dll","/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','Core.cs','Ui.cs')
& "$framework\csc.exe" /out:CS2PreviewMapConverter.exe @opts
if($LASTEXITCODE -ne 0){throw 'Build failed'}

