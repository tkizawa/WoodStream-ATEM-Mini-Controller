# WoodStream ATEM Mini Controller

同一ネットワーク上のBlackmagic Design ATEM Mini Proを操作するWindowsデスクトップアプリです。
画面上部にアプリのバージョンを表示します。

## 必要な環境

- Windows
- .NET 10 SDK
- ATEM Mini ProとPCが通信できる同一ネットワーク

## 起動方法

```powershell
dotnet run --project .\ATEMController.csproj -p:Platform=x64 -c Release
```

ARM64環境では `x64` を `ARM64` に変更してください。

アプリ上部にATEMのIPv4アドレスを入力して接続してください。ATEM Software Controlまたはスイッチャーのネットワーク設定でアドレスを確認できます。通信にはUDPポート9910を使用します。

接続時にATEMのProgram・Preview入力、入力名、PIPおよび配信状態を読み取り、接続中もATEMからの更新を画面に反映します。PIPの状態はアップストリームキー1がDVEの場合に表示されます。

同じネットワーク上の機器を探すには、**機器を検索**を押し、検出候補からATEMを選択してください。選択するとIPアドレス欄に反映されますが、接続は「接続」を押すまで行いません。検索にはmDNS（UDP 5353）を使用するため、ネットワークやファイアウォールの設定によっては検出できません。候補にはATEM以外のBlackmagic機器が含まれる場合があります。見つからない場合はIPアドレスを手動で入力してください。

ATEM実機がない場合は、IPアドレス欄の横にある**シミュレーション**をオンにして「シミュレーション開始」を押してください。仮想のCamera A / Camera B / Gameplay / Slidesを使って、Program・Previewの選択、CUT、AUTO TRANSITIONを画面上で試せます。シミュレーション中は実機へ接続・送信しません。

## 操作

- **PROGRAM**のHDMIボタン: 選択した入力を即時にProgram出力へ切り替えます。
- **PREVIEW**のHDMIボタン: Preview入力を選びます。
- **CUT**: PreviewをProgramへ即時に切り替えます。
- **AUTO TRANSITION**: ATEMで設定されているトランジションを実行します。
- **PIP ON / PIP OFF**: ピクチャーインピクチャーの表示・非表示を切り替えます。ATEM Software Controlなどでアップストリームキー1をDVEに設定し、子画面の入力・位置・大きさを事前に設定してください。このボタンはそれらの設定を変更しません。DVE以外の場合はボタンが無効になります。
- **ON AIR**: ATEM Mini Pro / Pro ISO / Extreme / Extreme ISO のライブ配信を開始・停止します。事前にATEM Software Controlで配信先を設定してください。PIPとは独立して動作し、配信の接続中・停止中は操作できません。

シミュレーションではPIPと配信のオン・オフをそれぞれ表示しますが、映像の合成や配信は行いません。

## 設定

IPアドレス、シミュレーションの選択、ウィンドウの位置・サイズ・最大化状態を終了時に
`%LOCALAPPDATA%\WoodStream ATEM Mini Controller\settings.json` に保存し、次回起動時に復元します。
画面外の位置は中央に戻します。設定を読み込めない場合は警告し、既存ファイルを上書きしません。
表示言語はWindowsの表示言語に応じて日本語または英語を選択し、配色はWindowsのアプリのライト・ダーク設定に追従します。

## ライセンス

このアプリは [MIT License](LICENSE) の下で提供します。

ライブラリ: [AtemSharp](https://www.nuget.org/packages/AtemSharp)、[Zeroconf](https://www.nuget.org/packages/Zeroconf)（いずれもMIT）
