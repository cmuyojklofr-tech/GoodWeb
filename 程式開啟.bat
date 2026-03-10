@echo off
(
 cd /d "C:\Users\user\整體資料庫\東西\GoodWeb"
  dotnet build GoodWeb.Workbench.sln
  dotnet run --project src\App\GoodWeb.App.csproj
) | clip
