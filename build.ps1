param([switch]$Test,[string]$Output="ZapApp.exe")
$ErrorActionPreference='Stop'
$mode=if($Test){'/define:TEST'}else{'/define:RELEASE'}
Set-Location $PSScriptRoot
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" $mode /nologo /resource:Shell.xaml /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$Output" /win32icon:zap.ico /lib:"$f\WPF" /r:System.Drawing.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.ServiceProcess.dll,System.Web.Extensions.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Net.Http.dll *.cs
if ($LASTEXITCODE) {throw 'Build failed'}
