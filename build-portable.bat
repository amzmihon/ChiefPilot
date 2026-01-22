@echo off
REM ═══════════════════════════════════════════════════════════════════════════
REM ChiefPilot - Quick Debug Build Script
REM Created by: amzmihon
REM 
REM Use this for fast debug builds during development.
REM For release/distribution builds, use publish.bat instead.
REM ═══════════════════════════════════════════════════════════════════════════

setlocal enabledelayedexpansion

echo.
echo ═══════════════════════════════════════════════════════════════════════════
echo              ChiefPilot - Debug Build Script
echo              (For production builds, use publish.bat)
echo ═══════════════════════════════════════════════════════════════════════════
echo.

set OUTPUT_DIR=bin\Publish\ChiefPilot-Portable
set ENGINE_DIR=%OUTPUT_DIR%\Engine
set MISSING_FILES=0

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 1: Pre-flight check for Engine files
REM ═══════════════════════════════════════════════════════════════════════════
echo [1/6] Checking Engine folder prerequisites...

if not exist "Engine\llama-server.exe" (
    echo [ERROR] Engine\llama-server.exe not found!
    set MISSING_FILES=1
) else (
    echo    [OK] llama-server.exe
)

if not exist "Engine\llama.dll" (
    echo [ERROR] Engine\llama.dll not found!
    set MISSING_FILES=1
) else (
    echo    [OK] llama.dll
)

if not exist "Engine\ggml.dll" (
    echo [ERROR] Engine\ggml.dll not found!
    set MISSING_FILES=1
) else (
    echo    [OK] ggml.dll
)

REM Check for OpenMP runtime (CRITICAL)
set OPENMP_FOUND=0
if exist "Engine\libomp140.x86_64.dll" (
    echo    [OK] libomp140.x86_64.dll (OpenMP runtime)
    set OPENMP_FOUND=1
)
if exist "Engine\libomp.dll" (
    echo    [OK] libomp.dll (OpenMP runtime)
    set OPENMP_FOUND=1
)
if exist "Engine\vcomp140.dll" (
    echo    [OK] vcomp140.dll (OpenMP runtime)
    set OPENMP_FOUND=1
)

if %OPENMP_FOUND%==0 (
    echo.
    echo ═══════════════════════════════════════════════════════════════════════════
    echo [CRITICAL] OpenMP runtime DLL not found!
    echo ═══════════════════════════════════════════════════════════════════════════
    echo.
    echo    libomp140.x86_64.dll is REQUIRED for portable deployment!
    echo    Without it, the app WILL CRASH on other computers.
    echo.
    echo    Where to find it:
    echo      - C:\Program Files\LLVM\bin\libomp140.x86_64.dll
    echo      - Your BitNet build output folder
    echo.
    echo    Copy it to: %CD%\Engine\
    echo.
    echo ═══════════════════════════════════════════════════════════════════════════
    set MISSING_FILES=1
)

if %MISSING_FILES%==1 (
    echo.
    echo [ERROR] Required files missing. Please add them to Engine folder and retry.
    pause
    exit /b 1
)

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 2: Clean previous build
REM ═══════════════════════════════════════════════════════════════════════════
echo [2/6] Cleaning previous build...
if exist "%OUTPUT_DIR%" rmdir /s /q "%OUTPUT_DIR%"

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 3: Build using dotnet publish (Debug)
REM ═══════════════════════════════════════════════════════════════════════════
echo [3/6] Building Debug configuration with dotnet publish...

dotnet publish ChiefPilot.csproj ^
    -c Debug ^
    -r win-x64 ^
    --self-contained true ^
    -p:PublishDir="%OUTPUT_DIR%" ^
    --verbosity minimal

if errorlevel 1 (
    echo.
    echo [ERROR] Build failed!
    pause
    exit /b 1
)

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 4: Verify core files
REM ═══════════════════════════════════════════════════════════════════════════
echo [4/6] Verifying published files...

if not exist "%OUTPUT_DIR%\ChiefPilot.exe" (
    echo [ERROR] ChiefPilot.exe not found in output!
    pause
    exit /b 1
)
echo    [OK] ChiefPilot.exe

if not exist "%ENGINE_DIR%\llama-server.exe" (
    echo [ERROR] Engine\llama-server.exe not copied!
    pause
    exit /b 1
)
echo    [OK] Engine\llama-server.exe

if not exist "%ENGINE_DIR%\llama.dll" echo [WARNING] Engine\llama.dll missing
if not exist "%ENGINE_DIR%\ggml.dll" echo [WARNING] Engine\ggml.dll missing

REM Verify OpenMP
set OPENMP_OUTPUT=0
if exist "%ENGINE_DIR%\libomp140.x86_64.dll" set OPENMP_OUTPUT=1
if exist "%ENGINE_DIR%\libomp.dll" set OPENMP_OUTPUT=1
if exist "%ENGINE_DIR%\vcomp140.dll" set OPENMP_OUTPUT=1

if %OPENMP_OUTPUT%==1 (
    echo    [OK] OpenMP runtime copied
) else (
    echo [ERROR] OpenMP runtime not in output! Copy manually.
)

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 5: Check for model
REM ═══════════════════════════════════════════════════════════════════════════
echo [5/6] Checking for AI model...

set MODEL_FOUND=0
for /r "%ENGINE_DIR%" %%f in (*.gguf) do (
    set MODEL_FOUND=1
    echo    [OK] Model: %%~nxf
)

if %MODEL_FOUND%==0 (
    echo    [WARNING] No AI model found. Users need to download separately.
)

REM ═══════════════════════════════════════════════════════════════════════════
REM Step 6: Summary
REM ═══════════════════════════════════════════════════════════════════════════
echo [6/6] Build complete!
echo.
echo ═══════════════════════════════════════════════════════════════════════════
echo BUILD SUCCESSFUL (Debug)
echo ═══════════════════════════════════════════════════════════════════════════
echo.
echo    Output: %OUTPUT_DIR%
echo.
echo    For production/release builds, use: publish.bat
echo.
echo ═══════════════════════════════════════════════════════════════════════════

dir /b "%ENGINE_DIR%\*.dll" "%ENGINE_DIR%\*.exe" 2>nul

pause
