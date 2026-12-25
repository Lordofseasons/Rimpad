@echo off
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" 10.0.26100.0
if errorlevel 1 exit /b 1
cd /d "%~dp0work"
cl /nologo /std:c++20 /EHsc /O2 /MT /LD ..\src\Rimpad.Windows\Controls.cpp /Fe:RimpadNative.dll windowsapp.lib ole32.lib
