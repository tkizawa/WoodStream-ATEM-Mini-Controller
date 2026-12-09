# WoodStream ATEM Mini Controller 開発ガイド

共通ルール: [KizawaRule Rev 1](https://github.com/tkizawa/KizawaRule/blob/main/GEMINI.md)。

## プロジェクト概要

- WoodStream ATEM Mini Controller は、同一ネットワーク上の ATEM Mini Pro を遠隔操作する Windows デスクトップアプリです。
- 技術スタックは C#、.NET 10 (`net10.0-windows`)、WPF、ATEM 通信用の AtemSharp です。既存の構成を維持し、別の UI フレームワークや不要な依存関係を追加しないでください。
- IPv4 アドレスを指定して ATEM に接続し、Program・Preview の入力選択、Cut・Auto トランジション、PIP の表示切り替えを操作できます。
- 実機を使わずに操作を試せるシミュレーションモードがあります。シミュレーション中は実機に接続したりコマンドを送信したりしないでください。

## 主な構成

- `MainWindow.xaml` / `MainWindow.xaml.cs`: メイン画面、ATEM への接続と操作、状態表示、シミュレーション。
- `AtemDiscovery.cs`: mDNS を使った Blackmagic 機器の検索と IPv4 候補の抽出。
- `Resources/Strings.ja.xaml` / `Resources/Strings.en.xaml`: 画面に使用する日本語・英語の文言。
- `Resources/Theme.Light.xaml` / `Resources/Theme.Dark.xaml`: 共通テーマブラシ。
- `AppSettings.cs`: アプリ設定の保存と読み込み。
- `App.xaml` / `App.xaml.cs`: アプリケーションの起動設定。
- `ATEMController.csproj`: ターゲット、依存パッケージ、プラットフォーム、バージョンの設定。
- `README.md`: 起動方法と操作説明。

## 実装ルール

- ATEM 通信には既存の AtemSharp を利用し、接続・操作の失敗はステータス表示で知らせてください。
- 実機とシミュレーションの操作経路を区別し、未接続時や処理中に操作できない状態を維持してください。
- Program の切り替えは実際の出力に影響します。操作状態の表示や PIP の DVE 設定確認を保ち、意図しない実機操作を避けてください。
- ウィンドウの終了時の位置・サイズを保存し、次回起動時に復元してください。
- アプリの設定は保存可能にし、保存先は `%LOCALAPPDATA%\WoodStream ATEM Mini Controller` としてください。
- 設定ファイルは UTF-8 で保存し、日本語を Unicode エスケープせずに可読なまま保持してください。
- 画面表示文言は日本語・英語のリソースで管理し、Windows の表示言語に応じて選択してください。
- 色は共通のテーマブラシで管理し、Windows のライト・ダーク設定に追従してください。
- 既存の非同期処理、命名・書式のパターンに合わせ、変更に直接関係しない箇所は編集しないでください。
- 意図が分かりにくい処理には、必要に応じてコメントを記述してください。
- パッケージ追加の前に .NET 標準 API と既存パッケージで対応できるか確認してください。
- アプリの目的に沿ったアイコンを作成・設定し、`Assets/app.ico` を使用してプロジェクト設定との整合性を保ってください。

## ビルドとバージョン

- 開発には .NET 10 SDK が必要です。実機操作には ATEM Mini Pro と通信できるネットワークが必要です。
- ビルド・実行時は `ATEMController.csproj` の `x64` / `ARM64` プラットフォームを明示してください。

```powershell
dotnet restore ATEMController.csproj
dotnet build ATEMController.csproj -p:Platform=x64 -c Release
dotnet run --project ATEMController.csproj -p:Platform=x64 -c Release
```

- ARM64 環境では `x64` を `ARM64` に置き換えてください。発行時は対象に応じて `win-x64` または `win-arm64` の Runtime Identifier を明示してください。
- スタンドアロンインストーラーを作成する場合は `Installer/` に exe 形式で出力し、ファイル名にバージョン番号を含めてください。
- Microsoft Store 用パッケージを作成する場合は、x64・ARM64 の msix ファイルを `MSIX/` に出力してください。
- `Version`、`AssemblyVersion`、`FileVersion` は `ATEMController.csproj` で同期してください。未設定の場合の初期値は `1.0.0.0` です。
- バージョン更新を依頼された場合は、4要素 `a.b.c.d` の3番目の数値 `c` を1増やし、4番目の数値 `d` を `0` に戻してください（例: `1.0.0.7` → `1.0.1.0`）。同じコミットで `c` を増やした場合は、コードや機能の変更があっても `d` を追加で増やしません。
- バージョン更新の依頼がなく、アプリのコードや機能を変更した場合は、4番目の数値 `d` を1増やしてください（例: `1.0.0.0` → `1.0.0.1`）。
- バージョンを更新した場合は、その番号を日本語のコミットメッセージに明記してください。
- コミットメッセージは日本語で記述してください。
- `bin/`、`obj/`、`publish/`、`Installer/`、`MSIX/` の生成物はコミットしないでください。

## ライセンス

- 著作権者名を `Tomokazu Kizawa` として MIT ライセンス関連ファイルを作成してください。
