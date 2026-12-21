# AGENTS.md

給接手 ZapLib v3 的 AI / 開發者看的工作筆記。這份文件記錄本 repo 目前實際狀態（`v3` 分支）。

## 專案概覽

- **ZapLib v3** 是現代 **`.NET 8.0`** 跨平台 C# 工具函式庫（目前版本 `3.0.0-beta1`），採 SDK-style 多專案架構與 Central Package Management（`Directory.Packages.props`）。
- 舊版 `.NET Framework 4.7.2`（`v2.6.0`）保留於 `master` 分支；`v3` 分支已放棄 `.NET Framework`，拆分為 5 個模組化 NuGet 套件：
  - `src/ZapLib`（NuGet: `ZapLib`）— Core：`Fetch`、`Config`、`Crypto`、`PlatformValidator`、`MyLog`、`LogExecTime`、`JsonReader`、`JXPath`、`RegExp`、`ZipHelper`、`Cast`、`Mirror`、`QueryString`、`DynamicObject`、`ClassMirror`、`DllLoader`
  - `src/ZapLib.SqlServer`（NuGet: `ZapLib.SqlServer`）— `SQL`、`ExpParam`、`ISQLParam`、`SQLTypeAttribute`、`ISQLTypeAttribute`、`OrderBy`（`Microsoft.Data.SqlClient`）
  - `src/ZapLib.Oracle`（NuGet: `ZapLib.Oracle`）— `OracleSQL`（`Oracle.ManagedDataAccess.Core`）
  - `src/ZapLib.Mail`（NuGet: `ZapLib.Mail`）— `Mailer`（`MailKit`）
  - `src/ZapLib.AspNetCore`（NuGet: `ZapLib.AspNetCore`）— `[ValidPlatform]`、`ValidPlatformEndpointFilter`、`ValidPlatformMiddleware`、`AddZapLib()` 等擴充
- 各延伸套件維持既有 `ZapLib` / `ZapLib.Security` / `ZapLib.Utility` 命名空間，降低 v2 升級搬遷成本。

## 目錄地圖

- `Directory.Build.props` / `src/Directory.Build.props` / `tests/Directory.Build.props`：統一 TFM (`net8.0`)、版本號 (`3.0.0-beta1`)、NuGet metadata、NuGetAudit、XML 文件與測試設定。
- `Directory.Packages.props`：中央套件版本管理（CPM）。
- `nuget.config`：鎖定官方 `nuget.org`，確保公開環境可純淨還原。
- `src/`：5 個可打包 NuGet 專案。
- `tests/`：對應的 5 個 MSTest 單元／整合測試專案（全數離線可執行，無外部 DB 或網路相依）。
- `docs/`：DocFX 文件站來源（`docs/docfx.json` 指向 `../src/**/*.csproj`，`net8.0`）。`docs/api/*.yml`、`docs/_site/`、`docs/obj/` 為產物，不要手改。
- `.github/workflows/ci.yml`：Ubuntu CI（`dotnet restore` / `build` / `test` / `pack`）。
- `.github/workflows/release.yml`：透過 NuGet Trusted Publishing（OIDC `NuGet/login@v1`）於推送版本 Tag 時自動驗證、打包並發佈全部 5 個套件至 NuGet.org。
- `.github/workflows/docs.yml`：Ubuntu DocFX 建置與 GitHub Pages 部署。

## 建置、測試與打包

```powershell
# 還原並建置 Release（0 警告 0 錯誤）
dotnet build ZapLib.sln -c Release

# 執行全部 5 個測試專案（無外部 DB / 網路相依）
dotnet test ZapLib.sln -c Release

# 打包全部 5 個 NuGet 套件與符號包 (.nupkg / .snupkg)
dotnet pack ZapLib.sln -c Release -o artifacts/nupkgs
```

> 若開發機啟用 Windows App Control (WDAC / Smart App Control) 封鎖未簽章 DLL 載入測試主機（錯誤 `0x800711C7`），請於授權開發目錄或 GitHub Actions (`ci.yml`) 執行 `dotnet test`。

## 程式碼慣例

- 目標框架鎖定 `net8.0`（跨平台：檔案路徑一律使用 `Path.Combine`，禁止硬編 `\` 或 Windows 專屬 API）。
- public API 皆須具備完整 XML doc comment（`src/Directory.Build.props` 已啟用 `GenerateDocumentationFile`），避免產生 `CS1591` 警告。
- 新增 I/O 操作（HTTP / DB / Mail）時同時提供同步與原生 `async/await` + `CancellationToken` 方法，並妥善實作 `IDisposable` / `IAsyncDisposable`。
- `Config` 一律透過 `Microsoft.Extensions.Configuration` 讀取，單元測試使用 `Config.UseInMemory(...)` 並於 `[TestCleanup]` 呼叫 `Config.Reset()` / `Const.Reset()` 隔離狀態。
- 安全底線：絕不在原始碼硬編預設金鑰（`Const.Key` / `Const.GodKey` 預設 `null`）、絕不在日誌中記錄明文密碼或敏感連線資訊。
- 既有註解與文件維持繁體中文；API 名稱維持英文。
