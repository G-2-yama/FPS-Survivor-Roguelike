# BitBoss の実装例

通常の `TestEnemy/Bit_00.prefab` をベースに独立したPrefabを作成した。モデル・マテリアル・音・接触判定を引き継ぎ、大きさは2.5倍、HPは1500、攻撃力は8、ノックバック耐性は100%に設定。

## 試す

1. GameSceneをPlayする。
2. `Tools > Enemy > Bitボスを1体生成 (Play中)` を実行する。

既存の敵Generatorの空間から1体生成し、通常のプール・死亡・ドロップ処理に接続する。Sceneや既存Phaseの保存内容は変更しない。
GeneratorをHierarchyで選択してから実行すれば、そのGeneratorを利用する。未選択なら空中敵用のGeneratorを検索する。
大きい本体を置ける場所がない場合は生成を見送る。通常の敵生成上限による入れ替え対象にはなる。

通常の出現設定から使う場合は、`BitBoss.prefab` をPhaseDataの敵一覧へ登録する。`BitBoss_TestPhase.asset` も用意している（最低1体、出現間隔3600秒）。このPhaseは単発出現を保証するものではなく、撃破後は最低数を維持するため補充される。

## 行動

| 行動 | 移動 | 攻撃 | 予兆 | 後隙 |
|---|---|---|---|---|
| OrbitBurst | 半径12mを周回 | 狙い直しながら6連射 | 0.6秒 | 0.7秒 |
| FanShot | 停止 | 70度の5方向弾を3回 | 0.9秒 | 1.1秒 |
| RageRing | 逆方向へ速く周回 | 水平16方向弾を2回 | 1.1秒 | 1.2秒 |
| SpinFire | その場で毎秒180度回転 | 銃口の向きへ0.05秒間隔で60連射 | 0.85秒 | 1.0秒 |

RageRingはHP50%以下で候補に追加する。他の行動はすべてのHP帯で候補になる。
行動は重み付き抽選で選び、別の候補があれば連続して同じ行動を選ばない。
距離35m以内が攻撃条件。条件外またはクールタイム中は専用Approachで接近する。初回は距離18m以内で戦闘に入る。
予兆の開始時に本体が白く点滅する（既存WhiteFlashを利用）。

SpinFireは速度12m/sの小型弾を使い、`TimedEnemyProjectile` が4秒でプールへ返す。

通常版の能力値は `BitBoss_Config.asset`、EX版の能力値は `../BitBossEX/BitBossEX_Config.asset` で調整する。
`BitBoss_Action_*` で行動と選択条件、`BitBoss_Move_*` で移動、`BitBoss_Attack_*` で弾数・角度・連射間隔、`BitBoss_Bullet` と `BitBoss_SpinBullet` で弾速を調整する。
基礎HPと行動時間は動作確認用の初期値で、ゲーム全体に対する難易度調整は未実施。
