@echo off
setlocal
set SRC_DIR=%~dp0
set ROOT_DIR=%SRC_DIR%..
set HZ_DIR=%ROOT_DIR%\HZPackets

if not exist "%SRC_DIR%obj64" mkdir "%SRC_DIR%obj64"
if not exist "%SRC_DIR%obj32" mkdir "%SRC_DIR%obj32"

echo [1/2] Building HZNativeHook64.dll (x64)...
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
cl /nologo /O2 /MT /EHsc /W3 /LD "%SRC_DIR%HZNativeHook.cpp" /Fe:"%HZ_DIR%\HZNativeHook64.dll" /Fo:"%SRC_DIR%obj64\\" /link /DEF:"%SRC_DIR%HZNativeHook.def" /OPT:REF /OPT:ICF ws2_32.lib
if errorlevel 1 exit /b 1

echo [2/2] Building HZNativeHook32.dll (x86)...
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars32.bat" >nul
cl /nologo /O2 /MT /EHsc /W3 /LD "%SRC_DIR%HZNativeHook.cpp" /Fe:"%HZ_DIR%\HZNativeHook32.dll" /Fo:"%SRC_DIR%obj32\\" /link /DEF:"%SRC_DIR%HZNativeHook.def" /OPT:REF /OPT:ICF ws2_32.lib
if errorlevel 1 exit /b 1

del /q "%HZ_DIR%\HZNativeHook64.exp" "%HZ_DIR%\HZNativeHook64.lib" "%HZ_DIR%\HZNativeHook32.exp" "%HZ_DIR%\HZNativeHook32.lib" 2>nul
echo Native hook DLLs built successfully.
exit /b 0
