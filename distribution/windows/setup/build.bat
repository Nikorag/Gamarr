@REM SET SONARR_MAJOR_VERSION=4
@REM SET SONARR_VERSION=4.0.0.5
@REM SET BRANCH=develop
@REM SET FRAMEWORK=net8.0
@REM SET RUNTIME=win-x64

@REM A local inno folder, else Inno Setup 6 installed normally (CI installs it with Chocolatey).
IF EXIST inno\ISCC.exe (
  inno\ISCC.exe gamarr.iss
) ELSE (
  "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" gamarr.iss
)
IF ERRORLEVEL 1 EXIT /B 1
