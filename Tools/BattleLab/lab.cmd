@echo off
rem Builds the Battle Lab if something changed, then runs it: lab match current some-version
dotnet build "%~dp0Lab\BattleLab.csproj" -c Release -v q --nologo "-clp:ErrorsOnly;NoSummary" || exit /b 1
"%~dp0Lab\bin\Release\net9.0\BattleLab.exe" %*
