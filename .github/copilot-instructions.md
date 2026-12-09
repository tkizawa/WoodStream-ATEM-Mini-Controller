# WoodStream ATEM Mini Controller 開発ガイド

## プロジェクト概要

- WoodStream ATEM Mini Controller は、同一ネットワーク上の ATEM Mini Pro を遠隔操作する Windows デスクトップアプリです。
- 技術スタックは C#、.NET 10 (`net10.0-windows`)、WPF、MVVM (`CommunityToolkit.Mvvm`)、WebView2 です。既存の構成を維持し、別の UI フレームワークや不要な依存関係を追加しないでください。
- 商品抽出はユーザーが明示的に実行したときに、現在表示中のページだけを対象にします。自動巡回やバックグラウンドでのページ収集を追加しないでください。

## 主な構成

- `Views/MainWindow.xaml` / `.xaml.cs`: メイン画面、WebView2 の初期化・イベント連携、ウィンドウ状態の復元と保存。
- `ViewModels/MainViewModel.cs`: 検索条件、ページ抽出の実行、フィルター・並び替え、リンク生成・コピーの画面ロジック。
- `ViewModels/MainViewModel.cs` の `IWebBrowserBridge`: ViewModel と WebView2 の連携境界。ブラウザー操作はこの既存ブリッジを利用します。
- `Services/AmazonDomExtractor.cs`: 現在のページから情報を抽出する JavaScript と結果の解析。
- `Models/HuntedProduct.cs`, `Models/HuntSettings.cs`, `Models/CategoryItem.cs`: 商品、設定、カテゴリのモデル。
- `Services/SettingsService.cs`: 設定 JSON と WebView2 ユーザーデータの保存先。
- `Services/LocalizationService.cs`, `Resources/Strings.ja.xaml`, `Resources/Strings.en.xaml`: UI の日本語・英語リソース。
- `Services/ThemeService.cs`, `Resources/Theme.Dark.xaml`, `Resources/Theme.Light.xaml`, `App.xaml`: Windows のテーマに連動する配色と共有スタイル。
- `ATEMController.csproj`: ターゲット、依存パッケージ、プラットフォーム、バージョンの設定。

## 実装ルール

- 画面表示文言は XAML に直接埋め込まず、`Strings.ja.xaml` と `Strings.en.xaml` の対応するリソースキーに追加してください。Windows の表示言語による自動選択を維持してください。
- 色は `Theme.Dark.xaml` / `Theme.Light.xaml` の共通ブラシとして定義し、画面では `DynamicResource` を使用してください。Windows のライト・ダーク設定への追従を維持してください。
- 設定は `%LOCALAPPDATA%\AmaHunt\settings.json`、WebView2 のユーザーデータは `%LOCALAPPDATA%\AmaHunt\WebView2` に保存してください。JSON は UTF-8 で扱い、日本語を可読なまま保存してください。
- ウィンドウ位置・サイズ・最大化状態は `HuntSettings` に保存し、既存の画面外チェックを保ちながら次回起動時に復元してください。
- 商品情報や検索 URL を変更するときは、ASIN・価格・割引率・アフィリエイトタグの生成とコピー形式への影響を確認してください。トラッキング ID はユーザー設定として扱い、ソースコードやログに含めないでください。
- Amazon の DOM は変更される可能性があるため、抽出処理を変更するときは複数セレクターのフォールバックと、欠損・不正な値への対応を維持してください。
- エラーや状態の表示には既存のステータス表示とローカライズリソースを活用してください。既存の MVVM、非同期処理、命名・書式のパターンに合わせ、変更に直接関係しない箇所は編集しないでください。
- パッケージ追加の前に .NET 標準 API と既存パッケージで対応できるか確認してください。アイコンは `Assets/app.ico` を使用し、プロジェクト設定との整合性を保ってください。

## ビルドとバージョン

- 開発には .NET 10 SDK と WebView2 Runtime が必要です。
- ビルド・実行時は `ATEMController.csproj` の `x64` / `ARM64` プラットフォームを明示してください。

```powershell
dotnet restore ATEMController.csproj
dotnet build ATEMController.csproj -p:Platform=x64 -c Release
dotnet run --project ATEMController.csproj -p:Platform=x64 -c Release
```

- ARM64 環境では `x64` を `ARM64` に置き換えてください。発行時は対象に応じて `win-x64` または `win-arm64` の Runtime Identifier を明示してください。
- `Version`、`AssemblyVersion`、`FileVersion` は `ATEMController.csproj` で同期してください。未設定の場合の初期値は `1.0.0.0` です。
- バージョン更新を依頼された場合は、4要素 `a.b.c.d` の3番目の数値 `c` を1増やし、4番目の数値 `d` を `0` に戻してください（例: `1.0.0.7` → `1.0.1.0`）。
- バージョン更新の依頼がなく、アプリのコードや機能を変更した場合は、4番目の数値 `d` を1増やしてください（例: `1.0.0.0` → `1.0.0.1`）。同じ変更で `c` を増やした場合は、`d` を追加で増やしません。
- バージョンを更新した場合は、その番号を日本語のコミットメッセージに明記してください。
- `bin/`、`obj/`、`publish/`、`Installer/`、`MSIX/` の生成物はコミットしないでください。
