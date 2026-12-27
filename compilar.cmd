@echo off
rem apoio.png e apoio.txt (doacao, feitos por apoio\gerar.py) sao opcionais
set QR=
if exist "%~dp0apoio.png" set QR=/resource:"%~dp0apoio.png",apoio.png /resource:"%~dp0apoio.txt",apoio.txt
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /out:"%~dp0Mousero.exe" /win32icon:"%~dp0icone\mousero.ico" /resource:"%~dp0icone\mousero.ico",mousero.ico /resource:"%~dp0icone\mousero-parado.ico",mousero-parado.ico %QR% /r:System.Data.dll /r:System.Xml.dll /r:System.Web.Extensions.dll "%~dp0*.cs"
