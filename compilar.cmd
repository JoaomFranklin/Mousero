@echo off
rem apoio.png e apoio.txt (doacao) sao opcionais
setlocal
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe
set QR=
if exist "%~dp0apoio.png" set QR=/resource:"%~dp0apoio.png",apoio.png /resource:"%~dp0apoio.txt",apoio.txt
%CSC% /platform:x64 /out:"%~dp0Mousero.exe" /win32icon:"%~dp0icone\mousero.ico" /resource:"%~dp0icone\mousero.ico",mousero.ico /resource:"%~dp0icone\mousero-parado.ico",mousero-parado.ico /resource:"%~dp0assets\catalog\catalog.seed.json",catalog.seed.json %QR% /r:System.Data.dll /r:System.Xml.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll "%~dp0*.cs" || exit /b 1
%CSC% /out:"%~dp0Instalador-Atualizador Mousero.exe" /win32icon:"%~dp0icone\mousero.ico" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll "%~dp0instalador\Instalador.cs" "%~dp0Versao.cs" "%~dp0Tema.cs"
