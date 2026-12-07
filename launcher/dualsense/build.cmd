@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d %~dp0
cl /nologo /O2 /W3 /LD /utf-8 xinput_dualsense.c mouse.c /link /DEF:xinput1_4.def /OUT:xinput1_4.dll setupapi.lib hid.lib
