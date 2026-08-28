# PMX ロガー

菊水電子 PMX18-5A（コンパクト直流安定化電源）を LAN 経由で監視し、電圧・電流を CSV に記録する
簡易 GUI ソフトです。C# / .NET 8 / WinForms 製、外部 NuGet パッケージ・VISA ライブラリ不要。

## 動作要件

- Windows 10/11
- ネットワーク越しに PMX18-5A（またはPMX-Aシリーズ全般）と通信できる LAN 接続

配布用の自己完結 EXE（`publish\KikusuiLog.App.exe`）を使う場合、.NET のインストールは不要です。

## PMX 側の LAN 設定（初めて使う場合）

1. LAN ケーブルを PMX 背面の RJ-45 に挿す（ハブ/ルータ経由。直結ならクロス不要）
2. 本体の CONFIG キーを押し、CF20 を `LAn` に、CF30(DHCP)=on、CF31(AUTO IP)=on にする
3. LOCAL キーで設定モードを抜け、本体を再起動する
4. CONFIG キーで CF35〜CF38 を表示 → IP アドレスの 1〜4 番目の数値（例: 192/168/0/10 → 192.168.0.10）
5. ブラウザで `http://<そのIP>` が開けば通信できています

アプリのヘルプメニュー「接続のしかた」からも同じ手順を確認できます。

## 使い方

1. IP アドレスとポート（既定 5025）を入力し「接続」を押す
2. 「機器: KIKUSUI,PMX18-5A,...」と表示されれば接続成功
3. 保存先フォルダとファイル名、取得間隔を確認し「● ログ開始」を押す
4. 電圧・電流・電力の表示とグラフが更新され続けていればログ記録中
5. 「■ ログ停止」で記録を終了

PMX の実機が手元になくても「デモモード（機器なし）」にチェックを入れると、模擬データで
一通りの動作を確認できます。

## CSV 仕様

- 文字コード: UTF-8 (BOM 付き) / 改行: CRLF
- 列: `timestamp,elapsed_s,voltage_V,current_A,power_W,mode,output,alarm`
- `mode`/`output`/`alarm` は最大 1Hz でしか更新されないステータス問い合わせの結果を反映（詳細な
  電圧・電流は毎サンプル取得）
- 同名ファイルが既にある場合は `_1`, `_2` ... を自動付与
- 記録中も他アプリ（Excel 等）から読み取り専用で開けます
- 通信エラー発生時はその回の記録をスキップし、自動再接続（既定 ON）で復帰後もログを継続します。
  同じフォルダに `<ファイル名>.events.txt` として接続・切断・エラーの履歴が残ります

## 開発

```powershell
dotnet build KikusuiLog.sln -c Release
dotnet test  KikusuiLog.sln -c Release

# 自己完結の単一 EXE を publish フォルダに生成
dotnet publish src\KikusuiLog.App\KikusuiLog.App.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish
```

`KikusuiLog.Core` は UI に依存しないロジック層で、実機がなくても `dotnet test` だけで
SCPI 応答パース・CSV 出力・再接続動作まで自動検証できます。

## 今後の課題（今回のスコープ外）

- 出力 ON/OFF・電圧/電流/OVP/OCP の設定変更（現状は読み取り専用）
- USB(USBTMC) / RS232C 接続
- 複数台の同時ロギング
