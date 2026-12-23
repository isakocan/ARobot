@echo off
rem araki_konum.dll (Windows x64). OpenCV 4.11: C:\opencv\opencv  Cikti: unity\Assets\Plugins\x86_64
setlocal
set "OCV=C:\opencv\opencv\build"
if not "%OPENCV_YOLU%"=="" set "OCV=%OPENCV_YOLU%"
set "CIKTI=%~1"
if "%CIKTI%"=="" set "CIKTI=%~dp0..\..\unity\Assets\Plugins\x86_64"
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul
set "ARA=%TEMP%\araki_konum_derle"
if not exist "%ARA%" mkdir "%ARA%"
cl /nologo /std:c++17 /O2 /fp:fast /EHsc /MD /utf-8 /LD /I"%OCV%\include" "%~dp0araki_konum.cpp" /Fo"%ARA%\\" /Fe"%ARA%\araki_konum.dll" /link /LIBPATH:"%OCV%\x64\vc16\lib" opencv_world4110.lib || exit /b 1
copy /y "%ARA%\araki_konum.dll" "%CIKTI%\araki_konum.dll" >nul || exit /b 1
if not exist "%CIKTI%\opencv_world4110.dll" copy /y "%OCV%\x64\vc16\bin\opencv_world4110.dll" "%CIKTI%\" >nul
echo Tamam: %CIKTI%\araki_konum.dll
