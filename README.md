# WoodStream ATEM Mini Controller

同一ネットワーク上のBlackmagic Design ATEM Mini Proを操作するWindowsデスクトップアプリです。

## 必要な環境

- Windows
- .NET 10 SDK
- ATEM Mini ProとPCが通信できる同一ネットワーク

## 起動方法

```powershell
dotnet run --project .\ATEMController.csproj
```

アプリ上部にATEMのIPv4アドレスを入力して接続してください。ATEM Software Controlまたはスイッチャーのネットワーク設定でアドレスを確認できます。通信にはUDPポート9910を使用します。

ATEM実機がない場合は、IPアドレス欄の横にある**シミュレーション**をオンにして「シミュレーション開始」を押してください。仮想のCamera A / Camera B / Gameplay / Slidesを使って、Program・Previewの選択、CUT、AUTO TRANSITIONを画面上で試せます。シミュレーション中は実機へ接続・送信しません。

## 操作

- **PROGRAM**のHDMIボタン: 選択した入力を即時にProgram出力へ切り替えます。
- **PREVIEW**のHDMIボタン: Preview入力を選びます。
- **CUT**: PreviewをProgramへ即時に切り替えます。
- **AUTO TRANSITION**: ATEMで設定されているトランジションを実行します。

ATEM接続ライブラリ: [AtemSharp](https://www.nuget.org/packages/AtemSharp) (MIT)
