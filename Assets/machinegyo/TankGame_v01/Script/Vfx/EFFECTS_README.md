# エフェクト基盤のまとめ

ゲームのロジックは「何が起きたか」を通知するだけにして、見た目(演出)は購読側が決める構成です。
Unity C# の前提で書いています。まだUnity上でコンパイル・動作確認はしていません。取り込んだら、最初にエラーの有無を確認してください。

## 1. ファイル一覧

| ファイル | 役割 | 置き場所 |
|---|---|---|
| `VfxKind.cs` | 演出の種類(enum)。値の並び順を変えない | プロジェクト内(どこでも) |
| `VfxHub.cs` | パーティクルのプール。再生の入口 | シーンに1つだけ |
| `VehicleEvents.cs` | 車両で起きた事実(発砲・被弾・撃破)の通知窓口と `HitInfo` | 各車両のプレハブ |
| `VehicleVfxEmitter.cs` | 車両ごとの演出係。通知を購読して演出し、排煙と砂煙は自動で出す | 各車両のプレハブ |
| `ParticleAutoDestroy.cs` | 子を含めて再生が終わったら、自動で `Destroy` する | プレハブに付ける、または生成後に `AddComponent` |

※ `TankVfxEmitter.cs`(最初の版)は、名称変更前の古い版です。使いません。取り込まずに捨ててください。
※ `VfxHub` は MonoBehaviour なので、ファイル名は必ず `VfxHub.cs` にします。

## 2. 全体の流れ

```
ActorController(ロジック)
   │ events.RaiseFired() / RaiseHit(info) / RaiseDied()
   ▼
VehicleEvents(通知の窓口)
   │ 購読
   ├─ VehicleVfxEmitter ──▶ VfxHub.Play(...)  → パーティクル
   ├─ (将来)音
   ├─ (将来)カメラ揺れ・ヒットストップ
   └─ (将来)被弾方向のUI
```

ロジック側は、演出のクラスを知らなくて済みます。音やUIを足すときは、同じイベントを購読する別クラスを書くだけです。

## 3. セットアップ手順

### 3-1. シーンに `VfxHub` を置く(1回だけ)
1. 空のGameObjectを作り、`VfxHub` を付ける。
2. `Entries` に、種類ごとのパーティクルのプレハブを登録する。

| 種類 | 用途 | 目安 |
|---|---|---|
| `PrimaryFlash` | 砲口炎 | prewarm 8 / maxCount 32 |
| `PrimarySmoke` | 砲口の煙 | prewarm 8 / maxCount 32 |
| `ExhaustSmoke` | 排煙 | 車両数に応じて多め(maxCountは実機で調整) |
| `DustTrail` | 砂煙 | 同上 |
| `ContactSpark` | 弾かれた火花 | prewarm 8 / maxCount 24 |
| `ContactDebris` | 貫通時の破片・煙 | prewarm 8 / maxCount 24 |
| `BurstEffect` | 撃破の爆発 | prewarm 4 / maxCount 16 |

- `maxCount` を超えたら、一番古いものを再利用する。重いときは、ここを下げる。
- `maxLifetime` は、ループ設定などで終わらないプレハブへの安全弁(既定10秒)。超えたら、新しい発生を止める。

### 3-2. パーティクルのプレハブの条件
- ルートに `ParticleSystem` がある(子の系統があってもよい。子の寿命も含めて待つ)。
- **Stop Action は `None` にする。** `Destroy` にすると、プールの要素が消えてしまう。
- `Looping` は、基本はオフ。
- 大きさは、`VfxHub.Play` の `scale` 引数で変わる(ルートの `localScale` を上書きする)。

### 3-3. 車両のプレハブに付ける
1. `VehicleEvents` を、ルート(`ActorController` と同じオブジェクト)に付ける。
2. `VehicleVfxEmitter` を付けて、次を設定する。
   - `Primary`: 砲口の位置(フラッシュの出る位置)
   - `Exhausts`: 排気口(複数可)
   - `Track Dust Points`: 砂煙の出る位置(履帯の後ろ側など)
   - `Max Speed`: 全速の目安(m/s)
   - **`Ground Mask`: 地面のレイヤーだけにする。** 既定の全レイヤーのままだと、砂煙の判定が、自分の車体のコライダーに当たってしまう。`Vehicle` レイヤーは外す。

## 4. ActorController への差し込み

```csharp
// フィールド
private VehicleEvents events;

// Start() 内
events = GetComponent<VehicleEvents>();

// 発砲(プレイヤー側 HandlePlayerControl)
if (isTriggerButton)
{
    if (launcher.Fire(TeamId, isPlayer)) events?.RaiseFired();
}

// 発砲(AI側 HandleAIControl)
if (launcher.Fire(TeamId, isPlayer))
{
    aimFailCount = 0; aimChaseTried = false;
    events?.RaiseFired();
    BeginRetreat();
}

// 撃破(OnBulletHit)
isDead = true;
events?.RaiseDied();    // Destroy の前に呼ぶ
```

### 被弾(`RaiseHit`)は、弾の衝突処理から
`OnBulletHit(float damage, bool byPlayer)` には、位置と法線が渡されません。弾の衝突処理で、次のように通知します。

```csharp
var ev = target.GetComponentInParent<VehicleEvents>();
ev?.RaiseHit(new HitInfo {
    point = contact.point,
    normal = contact.normal,
    penetrated = /* 貫通したか(通れば true、弾けば false) */,
    damage = damage,
    attackerTeam = teamId
});
```
※ 弾の衝突処理のファイルはまだ見ていません。取り込む前に、共有してもらえれば、実際の分岐に合わせて書きます。

## 5. 既存のエフェクトとの関係(二重にならないように)

- **砲口炎**: `ProjectileLauncher` が `muzzleFlashPrefab` を出しているなら、`VfxKind.PrimaryFlash` と二重になる。どちらか一方に統一する。
  - `ProjectileLauncher` 側を残す場合は、生成したエフェクトに `ParticleAutoDestroy` を付ける。
    ```csharp
    GameObject flash = GameObject.Instantiate(muzzleFlashPrefab, emitPoint.transform);
    flash.AddComponent<ParticleAutoDestroy>();
    ```
- **撃破の爆発**: `ActorController.OnBulletHit` の `Instantiate(particleObject, ...)` と、`VfxKind.BurstEffect` が二重になる。`BurstEffect` に移したら、`particleObject` の生成を外す。プールに移さず、直接生成するなら、`ParticleAutoDestroy` を付ける。

## 6. 守ってほしいルール

- `VfxKind` に種類を足すときは、**必ず末尾に追加**する(Inspectorの登録がずれるため)。
- イベントを購読するクラスは、`OnEnable` で登録し、`OnDisable` で必ず解除する(`VehicleVfxEmitter` はその書き方)。
- Unity 6以降では `rb.velocity` が `linearVelocity` になるが、`VehicleVfxEmitter` はバージョンで自動的に切り替わる。
- 通知の種類を増やしすぎない。足りないときだけ増やす。

## 7. 動作確認の順番

1. 5つのファイルを入れて、コンパイルエラーがないか確認する。
2. `VfxHub` を置き、`PrimaryFlash` だけ登録して、発砲で出るか確認する(`events?.RaiseFired()` を入れる)。
3. 排煙・砂煙を登録して、走ったときに出るか確認する。
4. 撃破の爆発を `BurstEffect` に移して、既存の `particleObject` を外す。
5. 弾の衝突処理から `RaiseHit` を呼んで、火花と破片を確認する。
6. 車両を増やして、重さを見て `maxCount` を調整する。
