# Builds DialedIn.exe and DialedIn-Setup.exe with the compiler that ships inside Windows. Nothing to install.
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $s=$PSScriptRoot; $out=if($args[0]){$args[0]}else{"$s\.."}
if(-not (Test-Path "$s\icon.ico")){ & "$s\icon.ps1" }
$refs='System.dll','System.Core.dll','System.Management.dll','System.Web.Extensions.dll','System.Xml.dll','System.Drawing.dll','System.Xaml.dll','WPF\PresentationFramework.dll','WPF\PresentationCore.dll','WPF\WindowsBase.dll','WPF\UIAutomationTypes.dll' | ForEach-Object{"/r:$fw\$_"}
$opt='/nologo','/target:winexe','/optimize+','/codepage:65001',"/win32icon:$s\icon.ico","/win32manifest:$s\app.manifest","/resource:$s\icon.ico,icon.ico","/resource:$s\Window.xaml,Window.xaml"
$app='Hardware','Tuner','Games','Monitor','Sessions','Fps','Draw','Update','App','Version' | ForEach-Object{"$s\$_.cs"}
& "$fw\csc.exe" $opt "/out:$out\DialedIn.exe" $refs $app; if($LASTEXITCODE){ exit 1 }
& "$fw\csc.exe" $opt "/out:$out\DialedIn-Setup.exe" "/resource:$out\DialedIn.exe,DialedIn.exe" $refs "$s\Setup.cs" "$s\Draw.cs" "$s\Version.cs"
