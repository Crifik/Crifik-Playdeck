@echo off
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /win32icon:game.ico /r:System.Management.dll /r:System.Web.Extensions.dll /target:winexe /out:CrifikPlaydeck.exe Hardware.cs Library.cs SystemInfo.cs Updates.cs Style.cs Main.cs Pages.cs
