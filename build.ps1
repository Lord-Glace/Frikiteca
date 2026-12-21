$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$net\csc.exe" /nologo /nowarn:0649 /target:winexe /win32icon:Frikiteca.ico /optimize+ /out:Frikiteca.exe /r:System.Web.Extensions.dll /r:"$net\WPF\PresentationCore.dll" /r:"$net\WPF\WindowsBase.dll" /r:System.Xaml.dll /resource:android/assets/anime.txt,anime.txt /resource:android/assets/studios.gz,studios.gz /resource:android/assets/genres.txt,genres.txt /r:System.Security.dll App.cs Personal.cs Recommend.cs Sync.cs Library.cs Updates.cs
if ($LASTEXITCODE) { throw "Error de compilación" }
