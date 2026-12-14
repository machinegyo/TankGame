# エフェクト基盤

ゲームのロジックは「何が起きたか」を通知するだけにして、見た目(演出)は購読側が決める構成です。
ロジックは演出のクラスを知らないので、演出・音・UIを足しても、ロジック側を変えずに済みます。

```
ロジック(ActorController / ProjectileController など)
   │ events.RaiseFired(info) / RaiseHit(info) / RaiseDied()
   ▼
VehicleEvents(通知の窓口)
   │ 購読
   ├─ VehicleVfxEmitter ──▶ VfxHub.Play(...) ──▶ パーティクル(プール)
   └─ 音・カメラ揺れ・UIなど、必要なものを同じ形で足せる
```

## ファイル

| ファイル | 役割 | 置き場所 |
|---|---|---|
| `VfxKind.cs` | 標準の演出の種類(enum) | プロジェクト内 |
| `VfxHub.cs` | パーティクルのプールと、再生の入口 | 車両が出るシーンに1つ |
| `VehicleEvents.cs` | 車両の通知窓口。`FireInfo`・`HitInfo` もここ | 各車両のルート |
| `VehicleVfxEmitter.cs` | 車両ごとの演出係。通知を購読して再生する | 各車両のルート |
| `ParticleAutoDestroy.cs` | 子を含めて再生が終わったら、自動で `Destroy` する | プレハブに付ける、または生成後に `AddComponent` |

`VfxHub` は MonoBehaviour なので、ファイル名は必ず `VfxHub.cs` にします。

## VfxHub

### 置き方
- 空のGameObjectに付ける。プレハブ化して、車両が出るシーンごとに置くのがおすすめ。
- シーンを読み込み直すと消える。置いていないシーンでは、演出は何も出ない(エラーにもならない)。全シーンで残すなら、`Awake` で `DontDestroyOnLoad(gameObject)` を呼ぶ(ルートのオブジェクトのみ)。

### 登録(Entries)
種類ごとに、プレハブを登録する。

| 項目 | 意味 |
|---|---|
| `prefab` | パーティクルのプレハブ。ルートが空のオブジェクトで、子に `ParticleSystem` がある形でもよい |
| `prewarm` | 最初に作っておく数 |
| `maxCount` | 最大同時数。超えたら、一番古いものを再利用する。重いときは、ここを下げる |
| `maxLifetime` | 終わらないもの(ループ設定など)への安全弁(秒)。超えたら、新しい発生を止める |

**未登録の種類は、何も起きず、エラーにもならない。**

### 再生のしかた(2通り)
```csharp
// 1) 種類で指定する(Inspectorに登録した標準の演出)
VfxHub.Play(VfxKind.ContactSpark, position, rotation, follow: null, scale: 1f);

// 2) プレハブを直接指定する(武器の.assetなど、データ側が持つプレハブ)。登録は要らない
VfxHub.Play(prefab, position, rotation, follow: null, scale: 1f);
```
- `follow` を渡すと、そのTransformの子になって追従する。追従先が破壊されると、再生中でも一緒に消える(プールは壊れない)。
- `scale` は、プレハブのルートの `localScale` を上書きする倍率。
- 2) のプレハブには、専用のプールが自動で作られる。上限は、`VfxHub` の `prefabPoolMaxCount` / `prefabPoolMaxLifetime`。

### プレハブの条件
- 子を含めて、`ParticleSystem` が1つ以上ある(ないと、警告を出して、再生しない)。
- **Stop Action は `None`。** `Destroy` にすると、プールの要素が消える。
- `Looping` は、基本はオフ。オンでも、`maxLifetime` で新しい発生が止まる(時間の決まった演出なら使える)。

## 通知(VehicleEvents)

ロジックは、事実を通知するだけ。

```csharp
events.RaiseFired(new FireInfo { effectPrefab = weapon.muzzleFlashPrefab, scale = weapon.muzzleEffectScale });
events.RaiseHit(new HitInfo { point = p, normal = n, penetrated = penetrated, damage = d, attackerTeam = team, scale = s });
events.RaiseDied();    // 破壊(Destroy)の前に呼ぶ
```

| イベント | 渡すもの | 意味 |
|---|---|---|
| `Fired` | `FireInfo`(`effectPrefab`, `scale`, `detached`) | 発砲した。`effectPrefab` が空なら、標準の演出(`PrimaryFlash` / `PrimarySmoke`)を使う。演出は、既定で砲口(`Primary`)の子として再生され、砲身が動いても発生点に追従する。`detached` が true なら、追従せず、その場に残す |
| `Hit` | `HitInfo`(位置、法線、貫通したか、ダメージ、撃ったチーム、`scale`) | 被弾した。法線は、当たった面の外向き |
| `Died` | なし | 撃破された |

- `scale` が 0 以下のときは、1 として扱う。
- 被弾の通知は、撃破の処理(車両が消える処理)より**前**に呼ぶ。消えた後だと、演出が出ない。
- `RaiseHit` は、当たった車両の `VehicleEvents` に対して呼ぶ(`GetComponentInParent<VehicleEvents>()` で、子のコライダーからでも取れる)。

## 車両側(VehicleVfxEmitter)

| 項目 | 意味 |
|---|---|
| `Primary` | 砲口の位置(発砲の演出が出る位置と向き) |
| `Exhausts` | 排気口(排煙が出る位置)。空なら、出ない |
| `Track Dust Points` | 砂煙の出る位置。空なら、出ない |
| `Max Speed` | 全速の目安。排煙・砂煙の量の基準 |
| `Ground Mask` | 砂煙の地面判定のレイヤー。**地面だけにする**(全レイヤーのままだと、自分の車体に当たる。車両のレイヤーは外す) |
| `Burst Effect Scale` | 撃破の演出の大きさ |

- 通知を、`OnEnable` で購読し、`OnDisable` で解除する。
- 排煙・砂煙は、車両の速度から自動で出る(`Exhausts` / `Track Dust Points` を設定した場合のみ)。
- 撃破(`Died`)の後は、排煙・砂煙は止まる。再配置するときは、`ResetState()` を呼ぶ。

## 武器・弾ごとの演出

- **種類(見た目)**: 武器のデータ(`.asset`)に、プレハブを設定し、`FireInfo.effectPrefab` で渡す。武器ごとに、別のプレハブを割り当てられる。
- **大きさ**: データ側に倍率の項目を持たせ、`scale` で渡す。弾の口径などから、自動で決めてもよい。
- **指定がないとき**: `effectPrefab` が空なら、標準の演出に切り替わる。それも未登録なら、何も出ない。

## 既存の演出と重ならないようにする

同じ事象に、2つの仕組みで演出を出すと、二重に見える。移行するときは、片方に統一する。
- 発砲: ロジック側(発射処理)で直接生成している演出がないか。
- 被弾・撃破: 弾や車両のスクリプトが、直接 `Instantiate` している演出がないか。

直接生成したパーティクルを残す場合は、`ParticleAutoDestroy` を付ける。
```csharp
var fx = Instantiate(prefab, parent);
fx.AddComponent<ParticleAutoDestroy>();    // 子を含めて、再生が終わったら消える
```
時間の見積もりではなく、実際の再生状況で判断するので、子のLifetime、`startDelay`、再生速度を考えなくてよい。

## ループする演出(燃える煙など)

- `VfxHub` は、**一定時間で終わる演出**(単発の煙・火花・爆発)用。
- 状態が続く間、出し続ける煙(燃える残骸など)は、**ループ設定のプレハブを、対象に子として付ける**のが単純。対象が消えれば、一緒に消える。`VfxHub` を通す必要はない。
- 外から止められる再生(`PlayLoop` とハンドル)が要るなら、`VfxHub` に足す。

## 拡張のしかた

**演出の種類を足す**
1. `VfxKind` の**末尾**に追加する(途中に入れると、Inspectorの登録がずれる)。
2. `VfxHub` に、プレハブを登録する。
3. 通知を受ける側(`VehicleVfxEmitter` など)から、`VfxHub.Play` を呼ぶ。

**通知を購読する処理(音、UIなど)を足す**
1. `VehicleEvents` を取得して、`OnEnable` で購読し、`OnDisable` で必ず解除する(`VehicleVfxEmitter` と同じ形)。
2. ロジック側は、変えなくてよい。

**通知の種類を足す**
- `VehicleEvents` にイベントと `Raise` メソッドを足す。増やしすぎると流れが追いにくくなるので、足りないときだけ増やす。

## 困ったとき

| 症状 | 確認すること |
|---|---|
| 何も出ない | シーンに `VfxHub` があるか / その種類(またはプレハブ)が登録されているか / `VehicleEvents` が車両のルートにあるか / `Primary` などの位置が設定されているか |
| 警告「ParticleSystem がありません」 | プレハブの子を含めて、`ParticleSystem` があるか |
| 同じ演出が二重に出る | 「既存の演出と重ならないようにする」を確認 |
| 砂煙が出ない・おかしい | `Ground Mask` が地面のレイヤーだけか / `Track Dust Points` が空でないか |
| 再生が終わらない・残る | プレハブが `Looping` でないか / `maxLifetime` を確認 |
| 車両が壊れたあとにエラーが出る | 購読を `OnDisable` で解除しているか |

## 動作環境
- Unity 6 以降と、それ以前の両方で動く(`Rigidbody` の速度は、バージョンで自動的に切り替わる)。
