# KKS_AssistVRPatcher

[English](README.md) / 日本語

コイカツサンシャイン（Koikatsu Sunshine、KKS）の公式 VR 向けの BepInEx 5 プラグインです。H シーンのメニューウィンドウ（体位などを選ぶウィンドウ）の表示 / 非表示に使うボタンを、設定で変更できるようにします。
KKS_AssistVR と ksPlugVR を併用したときに、B/Y ボタンで ksPlug の操作と同時にゲームのメニューウィンドウが開閉してしまう問題を解消するために作りました。KKS_AssistVR・ksPlugVR が無い環境でも動作します。ゲームのファイルは変更せず、Harmony で動きます。

- 対象のゲーム: `KoikatsuSunshine_VR`（通常モードの `KoikatsuSunshine` でも読み込まれますが、設定の編集だけを行い、パッチは当てません）
- 版: 0.2.1
- 設定ファイル: `BepInEx\config\kkttspj.kks.assistvrpatcher.cfg`

## 1. 背景

- ゲーム本来の仕様では、**グリップ**を押した瞬間にメニューウィンドウが開閉します。
- **KKS_AssistVR**（`niji.kks_assistvr`）は、これを **Menu ボタン（Quest では B/Y）** に書き換えます（KKS_AssistVR の設定では元に戻せません）。
  KKS_AssistVR の `Cancel MoveMode = true` のときはコントローラーのモードが切り替わらないため、B/Y を押した瞬間に必ずメニューウィンドウが開閉します。
- **ksPlugVR** も B/Y を使います（短押し = コントローラーのモード切り替え、長押し = ksPlug のメニュー）。
  このため KKS_AssistVR と ksPlugVR を併用すると、**B/Y を押すたびに、ksPlug の操作と同時にゲームのメニューウィンドウが開閉してしまいます**。
- また、ksPlugVR は自分でもゲームのメニューウィンドウを開閉します（1.6.7 以降）。
  Action モードの手でグリップを短く押して離すと開き、メニューウィンドウが表示されている状態でグリップを押すと閉じます（「短押しで ON、少し長押しで OFF」）。
  したがって ksPlugVR を入れていれば、ゲーム側の判定を止めても、グリップでメニューウィンドウを開閉できます。

## 2. 機能

ゲームの `VRHScene.VRProc` に、KKS_AssistVR の後で Transpiler を当て、メニューウィンドウの判定（`IsPressDownSelectHand(…, mode 0)`）を自前の関数に差し替えます。判定に使うボタンは設定 `ToggleButton` で選びます。

既定値の **「自動」** は、環境に応じて次のように決まります（H シーンで初めて判定するときにログに出します）。

| 環境 | 「自動」の結果 | 実際の操作 |
|---|---|---|
| ksPlugVR あり | **無効**（ゲーム側の判定を止める） | B/Y ではゲームのメニューウィンドウが開かず、ksPlug の操作だけになります。メニューウィンドウは ksPlugVR のグリップ操作（短押しで ON、少し長押しで OFF）で開閉します |
| ksPlugVR なし | **Grip**（ゲーム本来の仕様） | グリップを押した瞬間にメニューウィンドウが開閉します。B/Y では開閉しません |

注意: ksPlugVR が無い環境で「自動」（= Grip）を使う場合は、KKS_AssistVR のグリップムーブ（`GripMove Button`）を Grip 以外（例: Trigger）にしてください。同じボタンだと、移動のたびにメニューウィンドウが開閉します。

## 3. 動作確認

作者の環境（KKS_AssistVR 0.1.1.3、ksPlugVR 1.7.0 / 1.7.3、ksPlug なし）で、公式 VR の実機で確かめました。

- 「自動」の判定（ksPlugVR あり → 無効、なし → Grip）
- Grip・Menu（B と Y の両方）・Touchpad・Trigger での開閉、ゲーム中の設定の変更
- 通常モードで変更した設定が VR に引き継がれること

確かめていない範囲: KKS_AssistVR 0.1.1.4（メニューウィンドウのボタンの書き換えは 0.1.1.3 と同じ内容です）、上記以外の ksPlugVR の版。

## 4. 導入

1. BepInEx 5 を入れます（HF Patch などで入っていれば不要）。
2. [Releases](../../releases) の ZIP から `KKS_AssistVRPatcher.dll` を `BepInEx\plugins\KKS_AssistVRPatcher\` に置きます。

## 5. 設定（`BepInEx\config\kkttspj.kks.assistvrpatcher.cfg`）

| キー | 既定値 | 内容 |
|---|---|---|
| `[MenuWindow] ToggleButton` | 自動 | メニューウィンドウの表示 / 非表示に使うボタン。自動 / Grip（ゲーム本来）/ Menu（KKS_AssistVR と同じ）/ Trigger / Touchpad（スティックの押し込み）/ Touchpad_方向 / AssistVRのまま / 無効。ゲーム中に変更できます |
| `[MenuWindow] LogToggle` | true | 切り替えのボタンが押されたときにログを出します（動作確認用。ksPlugVR の操作で開閉したときは出ません） |

- 通常モードの KKS の ConfigurationManager からも変更できます（同じ cfg を VR 側でも読みます）。VR の起動中に変更しても、すぐに反映されます。
- 「無効」にすると、ksPlugVR が無い環境ではメニューウィンドウを開けなくなります。
- KKS_AssistVR の `Rotation Reset Button`（既定 Menu）など、KKS_AssistVR 自身の B/Y の割り当ては変更しません。

## 6. ログ

```
[AssistVRPatcher] VRHScene.VRProc の IsPressDownSelectHand（メニュー窓）を差し替えました（全体 3か所のうち1か所。差し替え前のボタンの定数: ldc.i4.2 NULL。…）。
[AssistVRPatcher] VRHScene.VRProc のパッチ: Transpiler = niji.kks_assistvr(優先度 400, TransVRProc)、kkttspj.kks.assistvrpatcher(優先度 0, VRProcTranspiler) / …
[AssistVRPatcher] VRHScene.VRProc のメニュー窓の ON/OFF のボタンを設定で選べるようにしました（設定 自動、KKS_AssistVR あり）。
[AssistVRPatcher] 設定「自動」: ksPlugVR あり → 無効（メニュー窓の開閉は ksPlugVR のグリップの操作に任せる）。
[AssistVRPatcher] メニュー窓の切り替え: 手 0、ボタン Grip（VRProc に書かれていたボタン Menu）
```

「差し替え前のボタンの定数」が `ldc.i4.2` であれば KKS_AssistVR の書き換えの後に当たっています（`ldc.i4.1` であれば KKS_AssistVR なし）。
差し替えられなかった場合は、Warning「差し替えられなかったため、設定 ToggleButton は効きません」が出ます。

## 7. ビルド

このフォルダをゲームのフォルダの直下に置き、`build_and_deploy.ps1` を実行します（.NET SDK が必要です）。`Release_KKS` をビルドします。
プロジェクトは `..\..\BepInEx\core\` と `..\..\KoikatsuSunshine_Data\Managed\` を参照します。KKS_AssistVR・ゲームの VR 用のアセンブリは参照しません（型はリフレクションで取ります）。
DLL は `..\Deploy\KKS_AssistVRPatcher\` にコピーされます。

## 8. 変更履歴

- 0.2.1: 通常モード（`KoikatsuSunshine`）でも読み込み、設定を編集できるようにしました（パッチは VR のみ）。最初の公開版です。

## 9. ライセンス

MIT（[LICENSE](LICENSE)）。無保証です。
ゲームのファイル、BepInEx、他のプラグインは含みません。
