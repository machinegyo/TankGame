using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ゲーム内の弾の当たり判定。跳弾と貫通は、運動エネルギーと装甲厚を比べる簡易モデルで、遊びの挙動を作るためのもの。現実の性能の予測や設計には使えない
public class ProjectileController : MonoBehaviour
{

    public float lifeTime = 3.0f;
    public float damage = 40.0f;
    public float mass = 6.8f;       // 弾体質量(kg) ProjectileLauncherから設定される
    public float caliber = 0.075f;  // 弾体直径(m) ProjectileLauncherから設定される

    [Header("跳弾・貫通の挙動")]
    public int maxBounces = 2;              // 跳弾できる最大回数
    public float bounceSpeedRetain = 0.6f;  // 跳弾時に残る速度の割合
    public float minExitSpeed = 5.0f;       // これを下回ったら装甲内で止まる(めり込み扱い)
    private int bounceCount = 0;

    // 統計・通知用：この弾が、すでに当たった対象（同じ対象への2回目以降は、数えない）
    private readonly HashSet<IHittable> notifiedTargets = new HashSet<IHittable>();

    // 物理用：貫通して、中にいるコライダー（外へ出たら、衝突を元に戻す）
    private readonly List<Collider> passedColliders = new List<Collider>();
    private Collider[] projectileColliders;

    private Rigidbody rb;
    private Vector3 lastVelocity;        // 物理計算の直前の速度。衝突後の rb.linearVelocity は、反発で向きが変わっているため
    private bool hasCollided = false;    // 最初の衝突までは、弾を進行方向へ向ける

    // 装甲の抵抗力の定数(N/m^2)。Tiger/Pantherの実測データから逆算した資料値の平均
    private const float ArmorResistance = 4700000000f;


    public int shooterTeamId = -1;    // 撃ったチーム。不明なら-1
    public bool triggerdByPlayer = false;    // 発射の瞬間に、プレイヤー操作の車両から撃たれたか（カウント用）

    public GameObject particleObject;

    // Start is called before the first frame update
    void Start()
    {
    }
    void Awake()
    {
        projectileColliders = GetComponentsInChildren<Collider>();
        rb = GetComponent<Rigidbody>();
    }

    // FixedUpdate は、そのステップの物理計算(と OnCollisionEnter)より前に呼ばれる
    void FixedUpdate()
    {
        lastVelocity = rb.linearVelocity;

        if (!hasCollided && lastVelocity.sqrMagnitude > 0.01f)
        {
            rb.rotation = Quaternion.LookRotation(lastVelocity);
        }
    }

    // Update is called once per frame
    void Update()
    {
        RestoreExitedColliders();

        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0)
        {
            Destroy(gameObject);
        }

        // 弾が一定の高さ以下になった場合は削除する（オプション）
        if (transform.position.y < -100.0f)
        {
            Destroy(gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        hasCollided = true;

        // 衝突直前の飛翔方向。発射直後で、まだ速度を保存していないときは、弾の向きを使う
        Vector3 impactDir = lastVelocity.sqrMagnitude > 0.01f ? lastVelocity.normalized : transform.forward;

        // 衝突したオブジェクトが、弾を受ける対象かを判定
        IHittable target = collision.collider.GetComponentInParent<IHittable>();    // 砲塔は別の Rigidbody なので、当たったコライダーから親をたどる

        Debug.DrawRay(collision.contacts[0].point, Vector3.up * 10f, Color.red, 5f);

        if (target == null) return;

        // 撃たれた側に、被弾を知らせる（貫通でも跳弾でも、衝撃は感じる）。同じチームでは反応させない
        if (target.TeamId >= 0 && shooterTeamId >= 0
            && ActorIdentity.GetRelation(shooterTeamId, target.TeamId) == Relation.Hostile)
        {
            // 同じ対象（親）への接触は、1発につき1回だけ処理する
            if (notifiedTargets.Add(target))
            {
                target.OnAttacked(impactDir);

                ProjectileEvents.NotifyHit(shooterTeamId, triggerdByPlayer);
            }
        }

        ContactPoint contact = collision.contacts[0];
        Vector3 normal = contact.normal;    // 装甲面の法線（外向き）
        float impactSpeed = collision.relativeVelocity.magnitude;

        // 弾の飛翔方向と法線の内積から入射角(法線からの角度)のcosを求める
        // 正面から垂直に当たった場合、-impactDirとnormalはほぼ同じ向きになりcosθ≈1(θ≈0°)
        float cosTheta = Mathf.Clamp(Vector3.Dot(-impactDir, normal), 0.0001f, 1f);    //  90°以上(かすめ当たり等)は貫通不可扱いにする
        float armorThicknessM = target.ArmorThicknessMm / 1000f;

        // 入射角(法線基準)からの見かけ上の装甲厚(m) = 実際の装甲厚 / cosθ
        float apparentThicknessM = armorThicknessM / cosTheta;

        // 運動エネルギーと断面積から貫通深度(m)を算出
        float area = Mathf.PI * (caliber * caliber) / 4f;
        float kineticEnergy = 0.5f * mass * impactSpeed * impactSpeed;
        float penetrationDepthM = kineticEnergy / (area * ArmorResistance);
        //Debug.Log("1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m): ");
        //Debug.Log($"1 / 2 * {mass}(kg) * {impactSpeed}(m/s) * {impactSpeed}(m/s) = {area}(m^2) * {ArmorResistance}(N/m^2) * {penetrationDepthM}(m)");

        if (penetrationDepthM >= apparentThicknessM)
        {
            // 貫通：命中数は、上の「同じ対象（親）への接触」で数え済み
            // 通り抜けた面（コライダー）の中にいる間だけ、その面との衝突を無視する
            IgnoreCollider(collision.collider);
            NotifyContactEffect(collision, contact, true);      // OnProjectileHit より前に呼ぶ
            target.OnProjectileHit(damage, triggerdByPlayer);
            Instantiate(particleObject, contact.point, Quaternion.identity);    // ContactDebris に移したら、この行を外す

            // 装甲を抜くのに使ったエネルギー分を差し引く
            float energyConsumed = area * ArmorResistance * apparentThicknessM;
            float remainingEnergy = Mathf.Max(0f, kineticEnergy - energyConsumed);
            float remainingSpeed = Mathf.Sqrt(2f * remainingEnergy / mass);

            if (remainingSpeed > minExitSpeed)
            {
                // 減速しつつ同じ方向へ飛び続ける
                rb.linearVelocity = impactDir * remainingSpeed;
                lastVelocity = rb.linearVelocity;    // 同じステップで続けて衝突した場合に備える
                transform.rotation = Quaternion.LookRotation(impactDir);
                transform.position = contact.point + impactDir * 0.05f; // 装甲にめり込まないよう少し押し出す
            }
            else
            {
                // エネルギー切れ：装甲内で停止(めり込み)扱い
                Destroy(gameObject);
            }
        }
        else
        {
            // 非貫通：跳弾
            bounceCount++;
            //Debug.Log("跳弾 " + bounceCount + "回目: " + collision.gameObject.name);
            NotifyContactEffect(collision, contact, false);     // 跳弾のたびに、火花を出す

            if (bounceCount > maxBounces)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 reflectDir = Vector3.Reflect(impactDir, normal).normalized;
            float speedAfterBounce = impactSpeed * bounceSpeedRetain;
            rb.linearVelocity = reflectDir * speedAfterBounce;
            lastVelocity = rb.linearVelocity;
            transform.rotation = Quaternion.LookRotation(reflectDir);
            transform.position = contact.point + reflectDir * 0.05f;
        }
    }

    private void IgnoreCollider(Collider passed)
    {
        if (passed == null || passedColliders.Contains(passed)) return;
        passedColliders.Add(passed);
        foreach (Collider b in projectileColliders)
        {
            Physics.IgnoreCollision(b, passed, true);
        }
    }

    // Update() の中で呼ぶ：弾が、通り抜けたコライダーの外へ出たら、衝突を元に戻す
    private void RestoreExitedColliders()
    {
        for (int i = passedColliders.Count - 1; i >= 0; i--)
        {
            Collider c = passedColliders[i];
            if (c == null)
            {
                passedColliders.RemoveAt(i);
                continue;
            }
            if (!c.bounds.Contains(transform.position))
            {
                foreach (Collider b in projectileColliders)
                {
                    Physics.IgnoreCollision(b, c, false);
                }
                passedColliders.RemoveAt(i);
            }
        }
    }

    // 当たった車両に、被弾の事実を通知する(演出や音は、受け取った側が決める)
    private void NotifyContactEffect(Collision collision, ContactPoint contact, bool penetrated)
    {
        var ev = collision.collider.GetComponentInParent<VehicleEvents>();
        if (ev == null) return;
        ev.RaiseHit(new HitInfo
        {
            point = contact.point,
            normal = contact.normal,
            penetrated = penetrated,
            damage = damage,
            attackerTeam = shooterTeamId,
            scale = caliber / 0.075f    // 口径で、火花の大きさを変える(75mm砲を、基準の 1 とする)
        });
    }
}
