# WoodStream ATEM Mini Controller

同一ネットワーク上のBlackmagic Design ATEM Mini Proを操作するWindowsデスクトップアプリです。
画面上部にアプリのバージョンを表示します。

## 必要な環境

- Windows
- .NET 10 SDK
- ATEM Mini ProとPCが通信できる同一ネットワーク

## 起動方法

```powershell
dotnet run --project .\ATEMController.csproj
```

アプリ上部にATEMのIPv4アドレスを入力して接続してください。ATEM Software Controlまたはスイッチャーのネットワーク設定でアドレスを確認できます。通信にはUDPポート9910を使用します。

同じネットワーク上の機器を探すには、**機器を検索**を押し、検出候補からATEMを選択してください。選択するとIPアドレス欄に反映されますが、接続は「接続」を押すまで行いません。検索にはmDNS（UDP 5353）を使用するため、ネットワークやファイアウォールの設定によっては検出できません。候補にはATEM以外のBlackmagic機器が含まれる場合があります。見つからない場合はIPアドレスを手動で入力してください。

ATEM実機がない場合は、IPアドレス欄の横にある**シミュレーション**をオンにして「シミュレーション開始」を押してください。仮想のCamera A / Camera B / Gameplay / Slidesを使って、Program・Previewの選択、CUT、AUTO TRANSITIONを画面上で試せます。シミュレーション中は実機へ接続・送信しません。

## 操作

- **PROGRAM**のHDMIボタン: 選択した入力を即時にProgram出力へ切り替えます。
- **PREVIEW**のHDMIボタン: Preview入力を選びます。
- **CUT**: PreviewをProgramへ即時に切り替えます。
- **AUTO TRANSITION**: ATEMで設定されているトランジションを実行します。
- **PIP ON / PIP OFF**: ピクチャーインピクチャーの表示・非表示を切り替えます。ATEM Software Controlなどでアップストリームキー1をDVEに設定し、子画面の入力・位置・大きさを事前に設定してください。このボタンはそれらの設定を変更しません。DVE以外の場合はボタンが無効になります。

シミュレーションではPIPのオン・オフを表示しますが、映像の合成は行いません。

ライブラリ: [AtemSharp](https://www.nuget.org/packages/AtemSharp)、[Zeroconf](https://www.nuget.org/packages/Zeroconf)（いずれもMIT）
