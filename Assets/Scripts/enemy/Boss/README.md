# ボスの行動制御

既存の敵Prefabを複製し、`EnemyBrain` と同じGameObjectに `BossCombatController` を追加する。
`Enemy`、`EnemyBrain`、`EnemyAttackController` の既存参照は引き続き設定する。
通常敵のPrefab、Scene、共有EnemyConfigを書き換える必要はない。

1. Projectの `Create > Enemy > Boss > Action` で行動アセットを作成する。
2. 行動の `Movement` と `Attack` に既存のパターンアセットを指定する。
3. `BossCombatController` の `Actions` に行動アセットを登録する。
4. 攻撃を持つ行動には、既存の攻撃担当にShot Point・Launcher・Target Providerを設定する。

例：周回移動＋BurstShot、停止（Movement未設定）＋BurstShot、追跡移動＋攻撃なし。
行動候補がない間は `Waiting Movement` で移動し、未設定なら停止する。
距離条件の外側から接近させる場合は、Waiting Movementに追跡用パターンを設定する。

## 選択と進行

- 初回は既存の追跡Stateを使い、EnemyConfigのEngage Distance内で戦闘を開始する。
- 戦闘中はボス制御が担当し、Engage Distanceの外に出ても行動を中断しない。
- 距離・現在HP割合・行動別クールタイムを満たす候補をWeightに応じて選ぶ。
- Avoid Immediate Repeatが有効なら、他に選択可能な行動があるときは直前の行動を除外する。
- `予兆 → 実行 → 後隙` の順で進む。各段階のUnityEventから演出を呼び出せる。
- 予兆中と後隙中は水平速度と角速度を止める。重力による落下は継続する。
- 実行開始時に指定AttackPatternを一度だけ開始し、Movementを物理更新ごとに実行する。
- Execution Durationは実行の最低時間。攻撃が長ければ完了まで移動を続ける。
- 攻撃設定が不足して開始できない行動は後隙へ進む。Attack未設定は移動だけの行動になる。
- Cooldownは後隙終了時、または中断時から数える。HP条件は次の選択時に評価する。
- HP条件で段階を作れる（例：前半用はMin Health Ratioを0.5、後半用はMax Health Ratioを0.5）。境界では両方が候補になる。

## 中断と再利用

ノックバックなどでCombatStateを離れると行動を中断し、既存の復帰経路（追跡State）へ戻る。
死亡時、対象喪失時、コンポーネント無効化時にも攻撃を中断する。
プールからの取得時は行動、直前の選択、行動クールタイム、攻撃担当のクールタイムをリセットする。
EnemyConfigとパターンSOには実行状態を書き込まない。

既存AttackPatternの弾種は引き続きProjectileLauncherのBulletDataに従う。
突進方向の固定など個体ごとの状態が必要な新規MovementPatternでは、共有SOに方向やタイマーを保存しないこと。
BitをベースにしたPrefabと行動アセットの実装例は `Assets/Datas/enemyDatas/Boss/BitBoss/README.md` を参照。

検証メニュー：`Tools > Enemy > ボス行動を検証`。
