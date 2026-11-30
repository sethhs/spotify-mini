@echo off
set F=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set M=C:\Windows\System32\WinMetadata
"%F%\csc.exe" /nologo /target:winexe /optimize+ /out:"%~dp0..\spotify-mini.exe" /win32icon:"%~dp0spotify-mini.ico" /resource:"%~dp0spotify-mini.ico",icon /resource:"%~dp0fonts\Figtree-Regular.ttf",regular.ttf /resource:"%~dp0fonts\Figtree-Bold.ttf",bold.ttf ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Security.dll ^
  /r:"%F%\System.Runtime.WindowsRuntime.dll" /r:"%F%\System.Runtime.dll" /r:"%F%\System.Threading.Tasks.dll" /r:"%F%\System.IO.dll" /r:"%F%\System.Runtime.InteropServices.WindowsRuntime.dll" ^
  /r:"%M%\Windows.Media.winmd" /r:"%M%\Windows.Foundation.winmd" /r:"%M%\Windows.Storage.winmd" ^
  "%~dp0*.cs"
