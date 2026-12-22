# PMX ロガー

菊水電子 PMX18-5A（コンパクト直流安定化電源）を **USB接続** で監視し、電圧・電流を CSV に記録する
簡易 GUI ソフトです。電圧・電流の設定変更、出力 ON/OFF にも対応しています。
C# / .NET 8 / WinForms 製、外部 NuGet パッケージ不要。

配布用 EXE は [Releases](../../releases) からダウンロードできます。

## 動作要件

- Windows 10/11
- PMX18-5A と接続する USB-B ケーブル
- **VISA ランタイム**（NI-VISA、Keysight IO Libraries、菊水純正 KI-VISA のいずれか）
  - USB(USBTMC) 通信に必要です。計測器を扱う PC には既にインストールされていることが多いです
  - 入っていない場合は [NI-VISA](https://www.ni.com/ja/support/downloads/drivers/download.ni-visa.html) 等を導入してください
  - LAN 接続（後述、非推奨）のみを使う場合は不要です

配布用の自己完結 EXE（`KikusuiLog.App.exe`）自体は .NET のインストール不要です。

## 使い方（USB接続・推奨）

### 自動モード（既定で ON）

1. USB-B ケーブルで PMX と PC を接続し、`KikusuiLog.App.exe` を起動する
2. 前回使った PMX（または USB 機器が 1 台だけのとき）へ自動で接続されます
3. 保存先フォルダだけ確認する（「参照...」で変更可）
4. PMX の出力を ON にする（本体のボタンでも、アプリの「出力 ON」でも可）→ **自動で記録が始まります**
5. 出力を OFF にする → **自動で記録が止まり**、サマリ CSV が出ます

- ファイル名は記録開始時刻から自動で付きます（例: `pmx_log_20261223_101500.csv`）
- 記録を手動で停止したときは、いったん出力を OFF にするまで自動再開しません
- 手動で操作したい場合は、「自動モード」のチェックを外し、「接続」→「ログ開始」/「ログ停止」を使います

USB(USBTMC) 接続中は機器側が自動的にリモート状態になり、本体パネルの操作がロックされます。
本体の **LOCAL** キーでいつでも手元操作に戻せます（アプリの接続は切れません）。

### 電圧・電流の設定、出力 ON/OFF

接続後（記録中でも可）、「出力設定」欄から電圧・電流の設定値を変更したり、出力を ON/OFF
できます。**出力中の実機に直接反映される操作なので、値をよく確認してから操作してください。**

PMX の実機が手元になくても「デモモード（機器なし）」にチェックを入れると、模擬データで
一通りの動作を確認できます。

## 消費電力・エネルギーの測定（Raspberry Pi CM4 など）

PMX を測定対象の電源として使い、負荷の消費電力・消費エネルギーを記録できます。

1. PMX の出力を対象機器の電源入力につなぐ（CM4 公式 IO ボードは 12V 入力。PMX18-5A は最大 18V）
2. 設定電圧・設定電流を決め（例: 12.0 V / 電流制限は余裕を見て 3 A 程度）、出力 ON にする
3. 出力を ON にして記録が始まったら、待機中に「マーカー」欄から `待機` を挿入、生成開始時に `生成開始`、終了時に `生成終了` を挿入
   （マーカー名は自由入力可。`bench.sh` のログと時刻を合わせる目印にもなります）
4. 「ログ停止」で `<ファイル名>.summary.csv` が出力されます

区間（マーカーからマーカーまで）ごとに、平均/最大/最小電力、エネルギー(J, Wh)が出ます。
「生成のためだけの電力」は、待機区間の平均電力 × 生成区間の時間を、生成区間のエネルギーから引いて求めます。

- サマリ列: `segment,label,start_s,end_s,duration_s,samples,mean_power_W,max_power_W,min_power_W,energy_J,energy_Wh`
- 先頭区間（最初のマーカーまで）のラベルは `start`
- 100〜300mA 級の待機電流は PMX の電流分解能に近く、誤差が目立つ場合があります

## LAN 接続について（非推奨・環境依存）

PMX18-5A は LAN(SCPI-RAW, ポート5025) にも対応していますが、ネットワーク環境（IPアドレスの
確認、ルーターの有無など）に依存するため、基本的には上記の USB 接続を使ってください。

LAN を使う場合は接続方式で「LAN」を選び、以下の手順で IP アドレスを確認します。

1. LAN ケーブルを PMX 背面の RJ-45 に挿す（ハブ/ルータ経由。直結ならクロス不要）
2. 本体の CONFIG キーを押し、CF20 を `LAn` に、CF30(DHCP)=on、CF31(AUTO IP)=on にする
3. LOCAL キーで設定モードを抜け、本体を再起動する
4. CONFIG キーで CF35〜CF38 を表示 → IP アドレスの 1〜4 番目の数値（例: 192/168/0/10 → 192.168.0.10）
   （PCと直結の場合は `169.254.x.x` になります）
5. ブラウザで `http://<そのIP>` が開けば通信できています
6. アプリの IP アドレス欄にその値を入力して「接続」

アプリのヘルプメニュー「接続のしかた」からも同じ手順を確認できます。

## CSV 仕様

- 文字コード: UTF-8 (BOM 付き) / 改行: CRLF
- 列: `timestamp,elapsed_s,voltage_V,current_A,power_W,mode,output,alarm,energy_J,energy_Wh,marker`
- `energy_J` / `energy_Wh` は記録開始からの積算エネルギー（電力を台形則で時間積分）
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
SCPI 応答パース・CSV 出力・再接続動作まで自動検証できます（USB(VISA)通信部分は実機依存のため
自動テスト対象外）。

## 今後の課題（今回のスコープ外）

- OVP/OCP の設定変更
- RS232C 接続
- 複数台の同時ロギング
