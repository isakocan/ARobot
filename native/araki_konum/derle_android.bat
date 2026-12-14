@echo off
rem libaraki_konum.so (Android arm64-v8a). OpenCV 4.11 statik: C:\opencv\opencv-android-arm64-install
setlocal
set "OCV=C:\opencv\opencv-android-arm64-install\sdk\native"
if not "%OPENCV_ANDROID_YOLU%"=="" set "OCV=%OPENCV_ANDROID_YOLU%"
set "NDK=C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Data\PlaybackEngines\AndroidPlayer\NDK"
if not "%ANDROID_NDK_HOME%"=="" set "NDK=%ANDROID_NDK_HOME%"
set "NDK_BIN=%NDK%\toolchains\llvm\prebuilt\windows-x86_64\bin"
set "CIKTI=%~1"
if "%CIKTI%"=="" set "CIKTI=%~dp0..\..\unity\Assets\Plugins\Android\arm64-v8a"
if not exist "%CIKTI%" mkdir "%CIKTI%"
set "ARA=%TEMP%\araki_konum_android_derle"
if not exist "%ARA%" mkdir "%ARA%"

call "%NDK_BIN%\aarch64-linux-android24-clang++.cmd" ^
  -std=c++17 -O3 -DNDEBUG ^
  -fPIC -fvisibility=hidden -fvisibility-inlines-hidden ^
  -ffunction-sections -fdata-sections ^
  -shared -static-libstdc++ ^
  -I"%OCV%\jni\include" ^
  "%~dp0araki_konum.cpp" ^
  -L"%OCV%\staticlibs\arm64-v8a" ^
  -L"%OCV%\3rdparty\libs\arm64-v8a" ^
  -lopencv_objdetect -lopencv_calib3d -lopencv_features2d -lopencv_flann -lopencv_imgproc -lopencv_core ^
  -lzlib -lcpufeatures ^
  -llog -lm -ldl ^
  -Wl,-soname,libaraki_konum.so ^
  -Wl,--gc-sections -Wl,--exclude-libs,ALL -Wl,--no-undefined -Wl,-z,max-page-size=16384 ^
  -o "%ARA%\libaraki_konum.so" || exit /b 1

"%NDK_BIN%\llvm-strip.exe" --strip-unneeded "%ARA%\libaraki_konum.so" || exit /b 1
copy /y "%ARA%\libaraki_konum.so" "%CIKTI%\libaraki_konum.so" >nul || exit /b 1
echo Tamam: %CIKTI%\libaraki_konum.so
