using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.AI;
using UnityEngine.UIElements.Experimental;

public class TankController : MonoBehaviour
{
    // 共通
    private Shooter shooter;
    public GameObject bulletPrefab;
    public GameObject firePoint;
    public GameObject particleObject;

    private Rigidbody rb;
    private MoveBarrel barrel;
    public SpawnManager spawnManager;       // スポーンマネージャーに敵の破壊を教えるため
    private bool isPlayer; // プレイヤーオブジェクトかどうかのフラグ
    private Vector3 lastHitNormal = Vector3.up;  // 前回の地形法線（初期値は水平）

    // 車両の性能
    public VehicleData vehicleData;           // プレハブごとに割り当てるScriptableObject
    private float currentHitPoint;            // 実行時のHPはScriptableObjectを直接減らさずここで持つ

    //public float tankSpeed = 15.0f;         　// 最高速度
    private float currentSpeed = 0f;        　// 現在の速度
    //public float acceleration = 5.0f;       　// 加速度
    //public float deceleration = 8.0f;       　// 減速度
    //public float maxClimbAngle = 35.0f;     　// 登坂限界角度
    //public float minSpeedMultiplier = 0.05f;　// 登坂限界時でも出せる速度（0.05fで5%）
    //public float slopeSpeedBoost = 0.5f;    　// 下り加速の強さ
    //public float tankRotateSpeed = 80.0f;　　 // 最高旋回速度
    //public float speedTurndecelerationRate = 0.5f; // 前進速度が出ているときの旋回減速比率
    //public float hitPoint = 100.0f;
    public float armorThicknessMm = 60.0f;   // 装甲厚(mm) 全周一律。Tiger用プレハブ=100、Sherman用プレハブ=60をInspectorで設定

    //public float sphearCastRadius = 0.2f;       // 地形の法線取得時に使用（Sphearにしたのは細かい凹凸でもスムーズになりそう）
    //public float huggingRotateSpeed = 0.1f;     // 地形追従時の回転速度
    //public float hoverHeight = 0.1f;            // 地形から浮く距離
    //public float groundCheckOffset = 2.0f;      // 地形判定用レイの上方向へのオフセット
    //public float groundCheckDistance = 10.0f;   // 地形判定用レイの下方向へのレイの長さ

    // NPCの挙動パラメーター
    private Transform target = null;        // 移動目標となるオブジェクト
    private Vector3 lastTargetPosition;     // 振動防止のため最後のオブジェクト位置を保存
    private float stopDistance = 20.0f;     // ターゲットの追尾を停止する距離
    private float safeDistance = 5.0f;      // ターゲットが近すぎたら距離を置く距離
    private float maxFireDistance = 200.0f;  // 射撃可能距離

    private float separationRadius = 120.0f;            // 近隣エージェントを検出する範囲
    private float separationDistanceThreshold = 30.0f;  // 分離を始める距離の閾値
    public float agentSpeed = 15.0f;                    // エージェントの移動速度
    private float agentDistanceThreshold = 0.1f;        // エージェントを追尾し続ける距離
    private float maxAgentLeadDistance = 200.0f;        // エージェントがこれ以上離れたら呼び戻す距離
    private float agentAwayTimer = 0f;                  // エージェントが離れてからの時間をカウントするタイマー
    private float agentpullbackTime = 60.0f;            // エージェントがこれ以上離れたら呼び戻す時間

    private NavMeshAgent navAgent;

    // ステート用
    [Header("AIステート")]
    public AIState state = AIState.Idle;        // 初期ステート（個体ごとにInspectorで変えられる）
    public float reactionTimeIdle = 1.0f;       // 待機中に発見するまでの反応時間
    public float reactionTimeSearch = 0.3f;     // 捜索中に再発見するまでの反応時間
    public float lostSightDelay = 0.5f;         // 見失ってから交戦をやめるまでの猶予
    public float searchDuration = 15f;          // 目的地に着いてから数える、捜索を続ける時間の上限
    private float searchTotalTimer = 0f;        // Search に入ってから数える、捜索を続ける時間
    public float searchTotalMax = 60f;　　　　　// Search に入ってから数える、捜索を続ける時間の上限
    public float searchArriveDistance = 8f;     // 捜索地点に着いたとみなす距離
    private float seenTimer = 0f;
    private float lostTimer = 0f;
    private float searchTimer = 0f;
    public enum AIState { Idle, Engage, Search, Alert }    // ステートの種類
    public enum EngageStyle { StopAndShoot, Chase }
    public enum EngagePhase { Hold, Relocate, Retreat, Cover, Advance, Evade, Reaim, Rout }
    private enum SpotKind { Cover, HullDown, Exposed }
    private struct Spot { public Vector3 pos; public float cost; }
    public enum Routine { Hold, Patrol }
    public enum PatrolMode { Loop, PingPong, Once }

    [Header("交戦")]
    public EngageStyle engageStyle = EngageStyle.StopAndShoot;    // 停止射撃（基本）/ 追撃（常に追い続ける）
    public float holdRangeRatio = 0.9f;       // 射程のこの割合以内なら、止まって撃つ
    public float holdResumeRatio = 1.1f;      // 射程のこの割合を超えたら、動き出す
    public float holdLostSightTime = 0.5f;    // 射線がこの秒数以上切れたら、動き出す
    private bool holding = false;             // 今、停止射撃で止まっているか
    private float noLineTimer = 0f;

    [Header("撃ったら動く")]
    public float relocateDistance = 35f;          // 横へ動く距離
    public float relocateArriveDistance = 6f;     // 着いたとみなす距離
    public float relocateMaxTime = 8f;            // 移動にかける最大の秒数
    public float relocateSpeedRatio = 0.6f;       // 移動の速度の割合
    public float fireSpeedLimit = 4f;             // 停止射撃タイプは、この速度以下でないと撃たない
    private EngagePhase phase = EngagePhase.Hold;

    private Vector3 phaseDest;
    private float phaseTimer = 0f;
    private float coverWait = 0f;
    private bool advanceIsHullDown = false;
    private int coverRayMask;
    private readonly List<Spot> spotBuffer = new List<Spot>();

    [Header("停止射撃中の向き")]
    public float hullFacingTolerance = 30f;    // 敵の方向からこの角度以内なら、車体の向きは変えない

    [Header("開けた場所での後退")]
    public float backoffDistance = 20f;       // 下がる距離
    public float backoffConeAngle = 30f;      // 敵と反対の方向から、この角度の範囲で探す（±この角度）

    [Header("遮蔽と再進出")]
    public float hullHeight = 1.3f;           // 車体の高さ（遮蔽判定のレイの高さ）
    public float turretHeight = 2.3f;         // 砲塔・車長の目の高さ
    public float[] spotRadii = { 20f, 40f, 60f };    // 遮蔽を探す距離
    public float retreatSpeedRatio = 0.9f;
    public float retreatMaxTime = 10f;
    public float coverWaitMin = 0.5f;         // 装填後、隠れたまま待つ秒数（最小）
    public float coverWaitMax = 2.0f;         // 同（最大）
    public float advanceSpeedRatio = 0.7f;
    public float advanceMaxTime = 12f;

    [Header("被弾への反応")]
    public float firstHitUncertainty = 90f;   // 最初の被弾で分かる方向の誤差（±度）
    public float uncertaintyDecay = 0.65f;    // 被弾ごとに、誤差に掛ける倍率
    public float minHitUncertainty = 15f;     // これ以上は、精度が上がらない
    public float alertDuration = 10f;         // 警戒を続ける時間。alertLookTimeのあと一周見終える時間が必要。短いと見終わる前に終わる。
    private Vector3 alertDirection = Vector3.forward;
    private float alertTimer = 0f;
    private int attackedCount = 0;
    [SerializeField] private float alertTurretDelay = 1.0f;    // 被弾してから、砲塔が反応して動き出すまでの秒数
    private bool alertTurretReacted = false;                   // 反応して、動き出したか

    [Header("被弾して位置を変える")]
    public float evadeAssumedRange = 120f;    // 撃った相手までの距離の仮定（遮蔽の判定に使う）
    public float evadeMaxTime = 6f;           // 移動にかける最大の秒数
    public float evadeSpeedRatio = 1.0f;
    public float evadeCooldown = 8f;          // 一度動いたら、この秒数は、また動かない
    private float nextEvadeTime = 0f;

    [Header("仰角・俯角の限界")]
    public float aimLimitMargin = 1.0f;       // 限界の少し手前で「届かない」と判断する余裕（度）
    public float unreachableAimTime = 1.5f;   // 届かない状態がこの秒数続いたら、対処する
    private bool aimOutOfLimits = false;
    private float aimLocalAngle = 0f;
    private float aimOutTimer = 0f;

    [Header("撃てる位置への移動")]
    public float aimSpotMargin = 2.0f;           // 位置の判断では、角度に余裕を多めに見る（度）。車体のロールを無視した推定のため
    public float[] reaimRadii = { 8f, 16f, 30f };    // 近い所から探す
    public float reaimMaxTime = 8f;
    public float reaimSpeedRatio = 0.7f;
    public int maxReaimAttempts = 3;             // 移動しても撃てない場合はEngagePhase{ Rout }
    private int aimFailCount = 0;

    [Header("撃てない時の対処")]
    public float aimChaseMinDistance = 50f;    // これ以上遠ければ、まず詰める
    public float aimChaseTime = 6f;
    public float routSpeedRatio = 1.0f;
    public float routMaxTime = 12f;
    public float routWaitTime = 8f;            // 敗走先で隠れて待つ秒数
    public float[] routRadii = { 40f, 70f, 100f };
    private float chaseUntil = 0f;
    private bool aimChaseTried = false;

    // TargetMemory用
    private VisionSensor vision;
    private TargetMemory memory;
    private MoveTurret turret;
    private bool GunnerLocked => gunnerLockTimer >= gunnerAcquireTime;
    private CommanderHead commander;
    private VisionSensor gunnerSensor;
    [SerializeField] private float gunnerAcquireTime = 1.0f;    // 砲手が目標を捉え続けてから、撃てるようになるまでの秒数
    [SerializeField] private float gunnerLockGrace = 0.3f;      // 一瞬見失っても、ロックを保つ猶予（秒）
    private float gunnerLockTimer = 0f;
    private float gunnerLostTimer = 0f;
    [SerializeField] private float alertLookTime = 1.5f;    // 被弾方向や最後の目撃位置を注視している時間。過ぎたら全周警戒へ

    [Header("平時の行動")]
    public Routine routine = Routine.Hold;
    public PatrolMode patrolMode = PatrolMode.Loop;
    public Transform[] waypoints;               // 巡回する地点（シーン上の空オブジェクト）
    public float waitAtWaypoint = 2f;           // 地点に着いてから、次へ向かうまでの待ち時間
    public float routineArriveDistance = 8f;    // 地点に着いたとみなす距離
    public float routineSpeedRatio = 0.6f;      // 平時の移動速度の割合（最高速度に対して）
    private int waypointIndex = 0;
    private bool patrolForward = true;
    private float waitTimer = 0f;

    private PathDriver driver;
    public bool edgeProbe = true;

    // プレイヤー用
    private bool isFiringButton = false;  // Input用フラグ
    private bool isDead = false;    // 勝敗判定用

    // Input System用
    private Vector2 moveInput = Vector2.zero;
    private UnityEngine.InputSystem.PlayerInput playerInput;
    private bool isBraking = false;
    private void OnBrakePerformed(InputAction.CallbackContext context) { isBraking = true; }
    private void OnBrakeCanceled(InputAction.CallbackContext context) { isBraking = false; }
    private void Awake()
    {
        // PlayerInput コンポーネントは同 GameObject にアタッチしておく
        playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
    }
    void Start()
    {
        barrel = GetComponentInChildren<MoveBarrel>();

        // vehicleDataの最初の武装(weapons[0])
        WeaponData weapon = vehicleData.weapons[0];
        BulletData bullet = weapon.compatibleBullets[weapon.defaultBulletIndex];

        shooter = new Shooter(bullet, firePoint, weapon.reloadTime, weapon.muzzleFlashPrefab);
        //shooter.SetBulletType("88mm");

        currentHitPoint = vehicleData.hitPoint;

        rb = GetComponent<Rigidbody>();
        lastTargetPosition = Vector3.positiveInfinity;
        isPlayer = CompareTag("Player"); // タグでプレイヤーオブジェクトかどうかを判定


        // コールバック登録（プレイヤーのみ）
        if (isPlayer && playerInput != null)
        {
            // Action Maps の "Player" を有効化
            playerInput.actions.FindActionMap("Player").Enable();

            // Fire：押した瞬間 / 離した瞬間
            playerInput.actions["Fire"].performed += OnFirePerformed;
            playerInput.actions["Fire"].canceled += OnFireCanceled;

            // Move：値が変化するたびに呼ばれる
            playerInput.actions["Move"].performed += OnMovePerformed;
            playerInput.actions["Move"].canceled += OnMoveCanceled;
            playerInput.actions["Brake"].performed += OnBrakePerformed;
            playerInput.actions["Brake"].canceled += OnBrakeCanceled;
        }

        // NPCのターゲットとなるオブジェクトを取得し設定
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        SetTarget(playerObject);

        if (!isPlayer)
        {
            navAgent = GetComponent<NavMeshAgent>();
            // NavMeshAgentから進行方向だけ取得したい
            if (navAgent != null)
            {
                navAgent.updatePosition = false;  // エージェントが位置を更新しないようにする
                navAgent.updateRotation = false;  // エージェントが回転を更新しないようにする
                navAgent.updateUpAxis = false;    // 起伏追従のため上方向の自動固定を解除する
                navAgent.speed = agentSpeed;
            }

            // TargetMemory用
            vision = GetComponent<VisionSensor>();
            // 砲手のセンサー：自分の子のうち、車長用（vision）以外のVisionSensor
            foreach (VisionSensor sensor in GetComponentsInChildren<VisionSensor>())
            {
                if (sensor != vision)
                {
                    gunnerSensor = sensor;
                    break;
                }
            }
            memory = GetComponent<TargetMemory>();
            turret = GetComponentInChildren<MoveTurret>();
            commander = GetComponentInChildren<CommanderHead>();

            // PathDriver用
            driver = GetComponent<PathDriver>();
            if (driver == null)
            {
                driver = gameObject.AddComponent<PathDriver>();
            }
        }

        if (!isPlayer && MissionObjective.Current != null)
        {
            MissionObjective.Current.RegisterEnemy(this);
        }

        coverRayMask = ~LayerMask.GetMask("Vehicle");
    }

    private void OnFirePerformed(InputAction.CallbackContext context)
    {
        isFiringButton = true;
    }

    private void OnFireCanceled(InputAction.CallbackContext context)
    {
        isFiringButton = false;
    }

    private void OnMovePerformed(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    private void OnMoveCanceled(InputAction.CallbackContext context)
    {
        moveInput = Vector2.zero;
    }

    void FixedUpdate()
    {
        if (isPlayer)
        {
            HandlePlayerMovement();
        }
        else
        {
            HandleEnemyMovement();
        }
    }

    void Update()
    {

    }

    // 共通の移動・地形追従処理（x=旋回入力, z=前後入力）
    private void MoveTank(float x, float z, bool brake = false)
    {
        // 旋回（速度が出ているときの旋回はゆっくり）
        float speedRatio = Mathf.Abs(currentSpeed) / vehicleData.tankSpeed;
        float currentRotateSpeed = vehicleData.tankRotateSpeed * (1f - speedRatio * vehicleData.speedTurndecelerationRate);
        Quaternion TurnedRotation = transform.rotation * Quaternion.Euler(Vector3.up * x * currentRotateSpeed * Time.deltaTime);

        // 地形の法線に合わせる
        int layerMask = ~LayerMask.GetMask("Vehicle");
        RaycastHit hitvalue;
        if (Physics.SphereCast(transform.position + Vector3.up * vehicleData.groundCheckOffset, vehicleData.sphearCastRadius, Vector3.down, out hitvalue, vehicleData.groundCheckDistance, layerMask))
        {
            lastHitNormal = hitvalue.normal;    // 法線を保存
            Debug.DrawRay(hitvalue.point, hitvalue.normal * 3f, Color.red);

            Vector3 newForward = Vector3.ProjectOnPlane(TurnedRotation * Vector3.forward, hitvalue.normal).normalized;
            Quaternion huggedRotation = Quaternion.LookRotation(newForward, hitvalue.normal);
            Quaternion finalRotation = Quaternion.Slerp(TurnedRotation, huggedRotation, vehicleData.huggingRotateSpeed);
            transform.rotation = finalRotation;
        }
        else
        {
            transform.rotation = TurnedRotation;
        }

        // 斜度から最高速度を計算
        float slope = Vector3.Angle(lastHitNormal, Vector3.up);

        // 前進方向が下り坂かどうか判定（前進・後退を考慮）
        Vector3 moveDirection = currentSpeed >= 0f ? transform.forward : -transform.forward;
        float downhillFactor = Vector3.Dot(moveDirection, Vector3.down);
        float slopeMultiplier;

        // 下りならdownhillFactorがプラス、上りならマイナス
        if (downhillFactor > 0f)
        {
            // 下り：速度が増す
            slopeMultiplier = 1f + downhillFactor * vehicleData.slopeSpeedBoost;
        }
        else
        {
            // 上り：速度が落ちる
            slopeMultiplier = Mathf.Max(vehicleData.minSpeedMultiplier, 1f - Mathf.Clamp01(slope / vehicleData.maxClimbAngle));
        }
        float targetSpeed = vehicleData.tankSpeed * slopeMultiplier * (brake ? 0f : z);
        //if (Mathf.Abs(z) > 0.1f && Mathf.Abs(currentSpeed) < 0.1f)
        //    Debug.LogWarning($"[停止内訳] {name} 斜度={slope:F1}° 傾斜係数={slopeMultiplier:F2} 目標速度={targetSpeed:F2}");

        //// 加速・減速
        //if (z != 0f)
        //{
        //    currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, vehicleData.acceleration * Time.deltaTime);
        //}
        //else
        //{
        //    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, vehicleData.deceleration * Time.deltaTime);
        //}

        // 加速・減速：目標の速度が、今より遅い（または逆向き）なら減速度、速いなら加速度を使う
        bool speedingUp = Mathf.Abs(targetSpeed) > Mathf.Abs(currentSpeed)
                          && (currentSpeed == 0f || Mathf.Sign(targetSpeed) == Mathf.Sign(currentSpeed));
        float rate = brake ? vehicleData.brakeDeceleration
                   : (speedingUp ? vehicleData.acceleration : vehicleData.deceleration);
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.deltaTime);

        // 前後移動
        Vector3 wantedPosition = transform.position + (transform.forward * currentSpeed * Time.deltaTime);

        // 敵のみ：進む先がNavMesh外なら、その場で止まる（安全装置）
        //if (!isPlayer && driver != null && Mathf.Abs(currentSpeed) > 0.01f)
        if (edgeProbe && !isPlayer && driver != null && Mathf.Abs(currentSpeed) > 0.01f)
        {
            Vector3 dir = currentSpeed > 0f ? transform.forward : -transform.forward;
            Vector3 probe = transform.position + dir * 3f;   // 3m先を調べる（車体長等から決めたい）

            bool aheadOk = driver.IsWalkableXZ(probe);
            bool hereOk = driver.IsWalkableXZ(transform.position);

            if (hereOk && !aheadOk)
            {
                bool near = NavMesh.SamplePosition(probe, out NavMeshHit ph, 15f, new NavMeshQueryFilter { agentTypeID = navAgent != null ? navAgent.agentTypeID : 0, areaMask = NavMesh.AllAreas });
                //Debug.LogWarning($"[縁プローブ停止] {name} 3m先のメッシュまで={(near ? ph.distance : -1):F2}m 高さ差={(near ? probe.y - ph.position.y : 0):F2} 前方のy成分={transform.forward.y:F2}");
                ////Debug.LogWarning($"[縁プローブ停止] {name} 位置={transform.position} 3m先={probe}");
                currentSpeed = 0f;
                wantedPosition = transform.position;
            }
        }

        // 地形の高さに合わせる
        wantedPosition.y = Terrain.activeTerrain.SampleHeight(wantedPosition) + vehicleData.hoverHeight;
        transform.position = wantedPosition;
    }

    protected virtual void HandlePlayerMovement()
    {
        float x = moveInput.x;   // 旋回 (A/D)
        float z = moveInput.y;   // 前後 (W/S)

        if (isFiringButton)
        {
            if (shooter.Fire())    // 発射
            {
                Debug.Assert(GameManager.instance != null, "GameManagerがありません。開始シーンを確認してください。");
                GameManager.instance.shotCount++;   // 発射数カウント
            }
        }
        shooter.Update();

        MoveTank(x, z, isBraking);

        // レティクルの先の座標を取得
        Vector3 lookAtPos = TpsCamera.tpsCamera.GetLookAtPos(vehicleData.sphearCastRadius, 3000.0f);
        Debug.DrawRay(lookAtPos, Vector3.right, Color.red);
        Debug.DrawRay(lookAtPos, Vector3.up, Color.green);
        Debug.DrawRay(lookAtPos, Vector3.forward, Color.blue);

        // 弾道計算して必要な仰角thetaを作る
        float bulletSpeed = shooter.GetBulletSpeed();
        float targetHeight = lookAtPos.y - firePoint.transform.position.y;
        Vector3 horizontalDir = new Vector3(
            lookAtPos.x - firePoint.transform.position.x,
            0,
            lookAtPos.z - firePoint.transform.position.z);    // 水平距離のみ
        float targetDistance = horizontalDir.magnitude;
        float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, targetDistance);

        if (theta.HasValue)
        {
            // Quaternion.AngleAxisで水平方向にthetaの仰角をつける
            Vector3 aimDirection = horizontalDir.normalized;
            aimDirection = Quaternion.AngleAxis(Mathf.Rad2Deg * (float)theta, Vector3.Cross(aimDirection, Vector3.up)) * aimDirection;

            // firePointPos + aimDirection * 1000fをワールド座標としてSetTargetPositionに渡す
            barrel.SetTargetPosition(firePoint.transform.position + aimDirection * 1000f);
        }
    }

    protected virtual void HandleEnemyMovement()
    {
        if (target == null)
        {
            return;
        }

        //if (CanFireAtTarget(target))
        //{
        //    // Debug.Log("射撃可能");
        //    shooter.Fire();
        //}
        //shooter.Update();

        UpdateAIState();
        UpdateCommander();
        UpdateGunnerLock();

        //if (vision != null && memory != null && memory.TryGetAimPosition(out Vector3 aimPos))
        // 照準と射撃：警戒中は撃たれた方向を向く。発砲は、交戦中で、今見えているときだけ
        if (state == AIState.Alert)
        {
            // 反応時間が過ぎたら、撃たれた方向へ向ける。一度反応したら、警戒が終わるまで保つ
            if (alertTimer >= alertTurretDelay)
            {
                alertTurretReacted = true;
            }
            if (alertTurretReacted)
            {
                turret.SetAimPosition(transform.position + alertDirection * 100f);
            }
            else
            {
                turret.SetAimPosition(turret.transform.position + turret.transform.forward * 100f);    // 反応するまでは、今の向きを保つ
            }
        }
        else if (state == AIState.Idle)
        {
            // 平時：砲塔と砲身は、車体の前方に戻しておく
            turret.SetAimPosition(transform.position + transform.forward * 100f);
            barrel.SetTargetPosition(firePoint.transform.position + transform.forward * 1000f);
        }
        else if (state != AIState.Idle && vision != null && memory != null && memory.TryGetAimPosition(out Vector3 aimPos))
        {
            turret.SetAimPosition(aimPos);
            bool aligned = AimBarrelAt(aimPos);

            if (state == AIState.Engage && vision.canSee && aimOutOfLimits) aimOutTimer += Time.deltaTime;
            else aimOutTimer = 0f;

            if (aimOutTimer >= unreachableAimTime)
            {
                TryGetRequiredElevationAt(transform.position, aimPos, out float est);
                Debug.LogWarning($"[仰角俯角の範囲外] {name} 実測={-aimLocalAngle:F1}° 推定={est:F1}° (上向き正。上限+{barrel.maxElevation} / 下限-{barrel.maxDepression})");
                aimOutTimer = 0f;
                BeginReaim(aimPos);
            }

            bool inRange = Vector3.Distance(transform.position, aimPos) <= maxFireDistance;

            bool slowEnough = engageStyle == EngageStyle.Chase || Time.time < chaseUntil || Mathf.Abs(currentSpeed) <= fireSpeedLimit;
            if (state == AIState.Engage && aligned && inRange && GunnerLocked && slowEnough)
            {
                if (shooter.Fire()) { aimFailCount = 0; aimChaseTried = false; BeginRetreat(); }
            }
        }
        shooter.Update();

        // 移動先の決定
        bool hasDestination = false;
        Vector3 destination = Vector3.zero;
        float stopDist = stopDistance;
        float safeDist = safeDistance;
        float speedRatio = 1f;    // 速度の割合

        //if (state != AIState.Idle && memory != null && memory.TryGetAimPosition(out Vector3 movePos))
        if ((state == AIState.Engage || state == AIState.Search) && memory != null && memory.TryGetAimPosition(out Vector3 movePos))
        {
            destination = movePos;
            if (driver.ClampToMesh(movePos, out Vector3 clamped)) destination = clamped;    // 目標がメッシュ外にいても目的地がその最寄りのメッシュ点に
            hasDestination = true;

            if (state == AIState.Search)
            {
                stopDist = searchArriveDistance;
                safeDist = 0f;
            }
        }
        else if (state == AIState.Idle && TryGetRoutineDestination(out Vector3 routineDest))
        {
            destination = routineDest;
            hasDestination = true;
            //stopDist = routineArriveDistance;
            stopDist = Mathf.Max(1f, routineArriveDistance - 2f);    // routineArriveDistanceの内側で止まる
            safeDist = 0f;
            speedRatio = routineSpeedRatio;
        }

        // 被弾して位置を変える（状態に関係なく動く）
        if (phase == EngagePhase.Evade && HandleEngagePhase(destination)) return;

        // Alert のときは、hasDestination が false
        if (!hasDestination)
        {
            //// 待機：その場に止まり、NavMeshAgentも車体の位置に戻しておく
            //if (navAgent != null && navAgent.isOnNavMesh)
            //{
            //    navAgent.ResetPath();
            //    navAgent.nextPosition = transform.position;
            //}
            //MoveTank(0f, 0f);
            //return;
            
            driver.ResetPath();
            MoveTank(0f, 0f);
            return;
        }

        // 近づきすぎたら、まっすぐ下がって距離を取る（交戦中だけ。経路は使わない）
        if (safeDist > 0f)
        {
            Vector3 toDest = destination - transform.position;
            toDest.y = 0f;
            if (toDest.magnitude < safeDist)
            {
                Vector3 behind = transform.position - transform.forward * 3f;
                if (driver.IsWalkableXZ(behind))
                {
                    driver.ResetPath();
                    MoveTank(0f, -0.5f);
                    return;
                }
                // 後ろがメッシュ外なら後退せず、下の通常処理（Drive）へ進む
            }
        }

        //// 撃ったあとの移動：装填の間に横へ動く。着いた、装填が終わって射線が通った、時間切れのいずれかで終わる
        //if (state == AIState.Engage && phase == EngagePhase.Relocate)
        //{
        //    relocateTimer += Time.deltaTime;
        //    Vector3 toRel = relocateDest - transform.position;
        //    toRel.y = 0f;

        //    bool arrived = toRel.magnitude <= relocateArriveDistance;
        //    bool readyToFire = !shooter.IsReloading() && vision != null && vision.canSee;

        //    if (arrived || readyToFire || relocateTimer >= relocateMaxTime)
        //    {
        //        phase = EngagePhase.Hold;
        //    }
        //    else
        //    {
        //        driver.Drive(vehicleData, currentSpeed, relocateDest, 2f, relocateSpeedRatio, out float rx, out float rz);
        //        MoveTank(rx, rz);
        //        return;
        //    }
        //}
        if (HandleEngagePhase(destination)) return;

        // 停止射撃：射線が通っていて射程内なら、強くブレーキをかけて止まる
        if (state == AIState.Engage && phase == EngagePhase.Hold && engageStyle == EngageStyle.StopAndShoot && Time.time >= chaseUntil && ShouldHold(destination))
        {
            driver.ResetPath();
            // 最後に見た位置のある方へ、車体を向ける（許容角度以内なら、そのまま）
            Vector3 facePos = (memory != null && memory.HasMemory) ? memory.LastKnownCenter : destination;
            MoveTank(HullFacingInput(facePos), 0f, true);
            return;
        }

        driver.Drive(vehicleData, currentSpeed, destination, stopDist, speedRatio, out float x, out float z);
        MoveTank(x, z);
        //LogStuck(x, z, hasDestination, destination);

        #region NavAgentを使った方式
        //Vector3 targetDirection = Vector3.zero;
        //if (navAgent != null && navAgent.isOnNavMesh)
        //{
        //    TrySetDestination(destination);

        //    //// エージェントの目的地をプレイヤーに設定
        //    //navAgent.SetDestination(target.position);

        //    // 高度（Y軸）の差で旋回が狂うのを防ぐため、水平ベクトルにする
        //    Vector3 agentPosHorizontal = new Vector3(navAgent.nextPosition.x, 0, navAgent.nextPosition.z);
        //    Vector3 tankPosHorizontal = new Vector3(transform.position.x, 0, transform.position.z);

        //    if (Vector3.Distance(agentPosHorizontal, tankPosHorizontal) > agentDistanceThreshold)
        //    {
        //        targetDirection = (agentPosHorizontal - tankPosHorizontal).normalized;
        //    }
        //    Debug.DrawRay(navAgent.nextPosition, Vector3.up * 4f, Color.yellow);
        //}

        //// 目標が左右どちらにあるか判断
        //Vector3 separationDirection = CalculateSeparationDirection();    // 分離ベクトル
        //Vector3 finalDirection = (targetDirection + separationDirection).normalized;
        ////float x = Vector3.Cross(transform.forward, finalDirection).y;    // 自身の前方ベクトルと移動方向の外積で左右判断（操舵：旋回成分）
        //// 進みたい方向までの角度（右が+、-180〜180度）
        //float angle = Vector3.SignedAngle(transform.forward, finalDirection, Vector3.up);

        //// 旋回：角度が大きいうちは全力で回り、45度以内に入ったら角度に比例して弱める
        //float x = Mathf.Clamp(angle / 45f, -1f, 1f);

        //// 向きの合い具合（正面=1、真横=0、真後ろ=-1）
        //float facing = Mathf.Cos(angle * Mathf.Deg2Rad);

        //// 目標が前後どちらにあるか判断
        //float crossProductFB = Vector3.Cross(-(transform.right), finalDirection).y;  // 自身の横方向ベクトルと移動方向の外積で前後判断
        //crossProductFB = Mathf.Clamp(crossProductFB, -1.0f, 1.0f);  // 正規化

        //// 目標との距離に応じて近づくか離れるかを決める
        //float distanceToTarget = Vector3.Distance(transform.position, target.position); // 目標までの距離を計算

        //float tacticalZ;    // 戦術判断（近づく/離れる/静止）
        //if (distanceToTarget < safeDistance)
        //{
        //    // 近づきすぎたら離れる
        //    tacticalZ = -1.0f;
        //}
        //else if (distanceToTarget > stopDistance)
        //{
        //    // 離れすぎたら近づく
        //    tacticalZ = 1.0f;
        //}
        //else
        //{
        //    // 移動しない
        //    tacticalZ = 0f;
        //}

        //// 到着の減速：目的地の手前で止まれる速度までに制限する
        //float remaining = Mathf.Max(0f, distanceToTarget - stopDist);
        //float vLimit = Mathf.Sqrt(2f * vehicleData.deceleration * 0.8f * remaining);    // 0.8は余裕
        //float arriveRatio = Mathf.Clamp01(vLimit / vehicleData.tankSpeed);

        //// 戦術判断（近づく/離れる/静止）と操舵の前後成分(crossProductFB)を合成。最高速度に対する割合の速度を合成。
        ////float z = tacticalZ * crossProductFB * speedRatio;
        //float z;
        //if (tacticalZ > 0f)
        //{
        //    // 近づくとき：向きが合っている分だけ進む。後ろの目標には、バックせず、その場で向きを変える
        //    //z = Mathf.Max(0f, facing) * speedRatio;
        //    z = Mathf.Max(0f, facing) * Mathf.Min(speedRatio, arriveRatio);
        //}
        //else
        //{
        //    // 離れるとき・止まるとき（今までの動き：目標を向いたままバックして離れる）
        //    z = tacticalZ * facing * speedRatio;
        //}

        //MoveTank(x, z);

        //if (navAgent != null && navAgent.isOnNavMesh)
        //{
        //    float currentLeadDistance = Vector3.Distance(navAgent.nextPosition, transform.position);
        //    // エージェントが離れすぎたら呼び戻す
        //    if (currentLeadDistance > maxAgentLeadDistance)
        //    {
        //        navAgent.nextPosition = transform.position;
        //    }

        //    // 時間が経過しすぎたら呼び戻す
        //    agentAwayTimer += Time.deltaTime;
        //    if (agentAwayTimer >= agentpullbackTime)
        //    {
        //        navAgent.nextPosition = transform.position;
        //        agentAwayTimer = 0f;
        //    }
        //}
        #endregion
    }

    //private bool CanFireAtTarget(Transform target)
    //{
    //    // 射撃可能な範囲内にターゲットがいる場合弾道を計算して射撃可能かどうかを判定して射撃できるかを返す
    //    // 1. 範囲外か判定
    //    float distanceToTarget = Vector3.Distance(transform.position, target.position);
    //    if (distanceToTarget > maxFireDistance)
    //    {
    //        return false;
    //    }

    //    // 2.弾道計算できるかを判定
    //    float bulletSpeed = shooter.GetBulletSpeed();
    //    float targetHeight = target.position.y - transform.position.y;
    //    Vector3 horizontalDir = new Vector3(
    //            target.position.x - firePoint.transform.position.x,
    //            0,
    //            target.position.z - firePoint.transform.position.z);    // 水平距離のみ
    //    float targetDistance = horizontalDir.magnitude;
    //    float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, targetDistance);
    //    if (theta.HasValue == false)
    //    {
    //        return false;
    //    }

    //    // Quaternion.AngleAxisで水平方向にthetaの仰角をつける
    //    Vector3 aimDirection = horizontalDir.normalized;
    //    aimDirection = Quaternion.AngleAxis(Mathf.Rad2Deg * (float)theta, Vector3.Cross(aimDirection, Vector3.up)) * aimDirection;
    //    barrel.SetTargetPosition(firePoint.transform.position + aimDirection * 1000f);    // firePointPos + aimDirection * 1000fをワールド座標としてSetTargetPositionに渡す

    //    // 3. 現在の砲身角度と比較して近似しているかを判定
    //    if (AreVectorsApproximatelyEqual(aimDirection, barrel.transform.forward) == false)
    //    {
    //        return false;
    //    }

    //    // 4. ターゲットとの間に障害物があるかを判定
    //    RaycastHit hit;
    //    if (Physics.Raycast(transform.position, target.position - transform.position, out hit, distanceToTarget))
    //    {
    //        if (hit.transform.CompareTag("Player") == false)
    //        {
    //            return false;
    //        }
    //    }

    //    // 5. すべての条件をクリアしたため射撃可能
    //    return true;
    //}

    float? CalculateFiringAngle(float bulletSpeed, float targetHeight, float targetDistance)
    {
        // 放物線で目標に当てる角度thetaを求める
        double g = -(Physics.gravity.y);             // 重力加速度(m/s^2)

        double v = bulletSpeed;      // 初速(m/s)
        double h = targetHeight;     // 目標までの高度(m)
        double s = targetDistance;   // 目標までの距離(m)

        double b = -1 * (2 * v * v * s) / (g * s * s);
        double c = 1 + (2 * v * v * h) / (g * s * s);

        double discriminant = b * b - 4 * c;    // 判別式

        if (discriminant >= 0)
        {
            // 解がある場合
            float tanTheta0 = (float)Math.Atan((-b - (float)Math.Sqrt(discriminant)) / 2);
            float tanTheta1 = (float)Math.Atan((-b + (float)Math.Sqrt(discriminant)) / 2);

            // 鋭角を選ぶ場合
            float theta = Math.Min(tanTheta0, tanTheta1);
            // Debug.Log("弾速: " + bulletSpeed);
            // Debug.Log("高度: " + targetHeight);
            // Debug.Log("距離: " + targetDistance);
            // Debug.Log("角度: " + Mathf.Rad2Deg * theta);    // 変換してDebug表示

            return theta;
        }
        else
        {
            // 解がない場合の処理
            //Debug.Log("解が存在しません");

            return null; // 仮の値を返す
        }
    }

    bool AreVectorsApproximatelyEqual(Vector3 vector1, Vector3 vector2, float tolerance = 0.01f)
    {
        // ベクトルの要素ごとの差を2乗し、その結果がtoleranceの2乗以下であれば、2つのベクトルは近似とする
        // toleranceは許容される誤差の範囲を指定とりま0.01ぐらい？
        vector1.Normalize();
        vector2.Normalize();
        //Debug.Log("vector1 + " + vector1);
        //Debug.Log("vector2 + " + vector2);

        float sqrMagnitudeDifference = (vector1 - vector2).sqrMagnitude;
        return sqrMagnitudeDifference <= tolerance * tolerance;
    }

    //private Vector3 CalculateSeparationDirection()
    //{
    //    Vector3 separationDirection = Vector3.zero;
    //    Collider[] colliders = Physics.OverlapSphere(transform.position, separationRadius);
    //    foreach (Collider collider in colliders)
    //    {
    //        if (collider.gameObject != gameObject)
    //        {
    //            Vector3 separationVector = transform.position - collider.transform.position;
    //            float separationDistance = separationVector.magnitude;

    //            // 分離距離内にある場合、遠ざかる方向ベクトルを加算
    //            if (separationDistance < separationDistanceThreshold)
    //            {
    //                float normalizedDistance = 1 - (separationDistance / separationDistanceThreshold); // 距離が近い程強く分離させる
    //                separationDirection += separationVector.normalized;
    //            }
    //        }
    //    }

    //    separationDirection.Normalize();

    //    return separationDirection;
    //}
    private Vector3 CalculateSeparationDirection()
    {
        Vector3 separationDirection = Vector3.zero;
        var counted = new HashSet<Transform>();
        Collider[] colliders = Physics.OverlapSphere(transform.position, separationDistanceThreshold);

        foreach (Collider collider in colliders)
        {
            Transform root = collider.transform.root;
            if (root == transform.root) continue;           // 自分自身（子のコライダーも）
            if (!root.CompareTag("Enemy")) continue;        // 離れる相手は、敵同士だけ
            if (!counted.Add(root)) continue;               // 1両につき1回だけ数える

            Vector3 v = transform.position - root.position;
            v.y = 0f;
            float d = v.magnitude;
            if (d < 0.01f || d >= separationDistanceThreshold) continue;

            separationDirection += v.normalized * (1f - d / separationDistanceThreshold);    // 近いほど強く
        }

        return Vector3.ClampMagnitude(separationDirection, 1f);
    }

    // 弾によるダメージ
    public void OnBulletHit(float damage)
    {
        if (isDead) return;    // 同じフレームに複数の弾が当たっても、撃破処理は1回だけ

        currentHitPoint -= damage; // ヒットポイントを減らす

        //// 仮：撃たれた敵は、プレイヤーの位置を知って、捜索に入る
        //// （後で、撃たれた方向だけを知る形に変える）
        //if (!isPlayer && memory != null && target != null)
        //{
        //    memory.ReportPosition(target.position + Vector3.up * 1.5f);
        //    if (state == AIState.Idle) ChangeState(AIState.Search);
        //}

        if (currentHitPoint <= 0)
        {
            // 破壊
            isDead = true;
            Destroy(gameObject);
            Instantiate(particleObject, this.transform.position, Quaternion.identity);

            if (MissionObjective.Current != null)
            {
                MissionObjective.Current.ReportDestroyed(this);
            }

            //if (isPlayer)
            //{
            //    GameManager.instance.Defeat();
            //}
            //else
            //{
            //    // 敵の撃破数を記録
            //    if (GameManager.instance != null)
            //    {
            //        GameManager.instance.killCount++;
            //    }

            //    // プレイヤーではなかったらスポーンマネージャーに敵の破壊を通知する
            //    if (spawnManager != null)
            //    {
            //        spawnManager.EnemyDestroyed();
            //    }
            //}

        }
    }

    void OnDestroy()
    {
        if (isPlayer && playerInput != null)
        {
            playerInput.actions["Fire"].performed -= OnFirePerformed;
            playerInput.actions["Fire"].canceled -= OnFireCanceled;
            playerInput.actions["Move"].performed -= OnMovePerformed;
            playerInput.actions["Move"].canceled -= OnMoveCanceled;
            playerInput.actions["Brake"].performed -= OnBrakePerformed;
            playerInput.actions["Brake"].canceled -= OnBrakeCanceled;
            playerInput.actions.Disable();
        }
    }

    // 移動目標を設定
    public void SetTarget(GameObject newTarget)
    {
        if (newTarget == null)
        {
            target = null;
            Debug.LogWarning("Invalid target. Target must have the 'Player' tag.");
        }
        else if (newTarget.CompareTag("Player"))
        {
            target = newTarget.transform;
        }
    }
    public Shooter GetShooter()
    {
        return shooter;
    }

    // 狙う座標へ向けて砲身の目標を更新し、その向きに砲身が揃っているかを返す
    private bool AimBarrelAt(Vector3 aimPos)
    {
        // 1.無し
        // 2.弾道計算できるかを判定
        float bulletSpeed = shooter.GetBulletSpeed();
        float targetHeight = aimPos.y - firePoint.transform.position.y;
        Vector3 horizontalDir = new Vector3(
            aimPos.x - firePoint.transform.position.x,
            0,
            aimPos.z - firePoint.transform.position.z);
        float targetDistance = horizontalDir.magnitude;

        float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, targetDistance);
        if (!theta.HasValue) { aimOutOfLimits = false; return false; }

        // Quaternion.AngleAxisで水平方向にthetaの仰角をつける
        Vector3 aimDirection = horizontalDir.normalized;
        aimDirection = Quaternion.AngleAxis(Mathf.Rad2Deg * (float)theta, Vector3.Cross(aimDirection, Vector3.up)) * aimDirection;
        aimOutOfLimits = !barrel.IsDirectionWithinLimits(aimDirection, aimLimitMargin, out aimLocalAngle);
        barrel.SetTargetPosition(firePoint.transform.position + aimDirection * 1000f);

        // 3. 現在の砲身角度と比較して近似しているかを判定
        return AreVectorsApproximatelyEqual(aimDirection, barrel.transform.forward);
    }

    private void UpdateAIState()
    {
        if (vision == null || memory == null) return;
        bool seen = vision.canSee;

        switch (state)
        {
            case AIState.Idle:
            case AIState.Alert:
            case AIState.Search:
                {
                    float need = (state == AIState.Idle) ? reactionTimeIdle : reactionTimeSearch;
                    if (seen)
                    {
                        seenTimer += Time.deltaTime;
                        if (seenTimer >= need)
                        {
                            ChangeState(AIState.Engage);
                            break;
                        }
                    }
                    else
                    {
                        seenTimer = 0f;
                    }

                    if (state == AIState.Alert)
                    {
                        alertTimer += Time.deltaTime;
                        if (alertTimer >= alertDuration) ChangeState(AIState.Idle);
                    }
                    else if (state == AIState.Search)
                    {
                        // 目的地に着くまでは数えない（遠いと、着く前に諦めてしまうため）
                        bool arrived = true;
                        if (memory.TryGetAimPosition(out Vector3 sp))
                        {
                            Vector3 d = sp - transform.position;
                            d.y = 0f;
                            arrived = d.magnitude <= searchArriveDistance + 2f;
                        }

                        if (arrived) searchTimer += Time.deltaTime;
                        searchTotalTimer += Time.deltaTime;
                        if (searchTimer >= searchDuration || searchTotalTimer >= searchTotalMax) ChangeState(AIState.Idle);

                    }
                    break;
                }
            case AIState.Engage:
                if (seen || phase != EngagePhase.Hold)
                {
                    lostTimer = 0f;
                }
                else
                {
                    lostTimer += Time.deltaTime;
                    if (lostTimer >= lostSightDelay) ChangeState(AIState.Search);
                }
                break;
        }
    }

    private void ChangeState(AIState next)
    {
        if (state == next) return;

        //Debug.Log($"{name}: {state} → {next}");
        state = next;
        seenTimer = 0f;
        lostTimer = 0f;
        searchTimer = 0f;
        searchTotalTimer = 0f;
        alertTimer = 0f;
        alertTurretReacted = false;
        gunnerLockTimer = 0f;
        gunnerLostTimer = 0f;
        holding = false;
        noLineTimer = 0f;
        phase = EngagePhase.Hold;
        phaseTimer = 0f;
        aimFailCount = 0;
        aimOutTimer = 0f;
        aimFailCount = 0;
        aimChaseTried = false;
        chaseUntil = 0f;

        if (next == AIState.Idle) attackedCount = 0;    // 落ち着いたら、被弾の記憶はリセット

        if (driver != null) driver.ResetPath();    // 状態が変わったら、古い経路を捨てるため
    }

    // 目的地をNavMesh上の点に補正してから設定する
    private bool TrySetDestination(Vector3 worldPos)
    {
        if (navAgent == null || !navAgent.isOnNavMesh) return false;
        if (NavMesh.SamplePosition(worldPos, out NavMeshHit hit, 15f, NavMesh.AllAreas))
        {
            return navAgent.SetDestination(hit.position);
        }
        return false;
    }

    public void OnAttacked(Vector3 impactDirection)
    {
        if (isPlayer || isDead) return;

        attackedCount++;

        // 弾が飛んできた方向の逆（水平）。実際に撃った方向
        Vector3 toShooter = -impactDirection;
        toShooter.y = 0f;
        if (toShooter.sqrMagnitude < 0.0001f) return;
        toShooter.Normalize();

        // 被弾が増えるほど、方向の誤差が小さくなる
        float uncertainty = Mathf.Max(minHitUncertainty,
            firstHitUncertainty * Mathf.Pow(uncertaintyDecay, attackedCount - 1));
        alertDirection = Quaternion.AngleAxis(UnityEngine.Random.Range(-uncertainty, uncertainty), Vector3.up) * toShooter;
        Debug.DrawRay(transform.position + Vector3.up * 2f, alertDirection * 20f, Color.magenta, 3f);

        if (state == AIState.Idle || state == AIState.Alert)
        {
            alertTimer = 0f;
            ChangeState(AIState.Alert);
        }

        // 撃たれたが、撃った相手を見つけられていないなら、位置を変える
        if (memory != null && !memory.AnySeeing
            && (phase == EngagePhase.Hold || phase == EngagePhase.Cover)
            && Time.time >= nextEvadeTime)
        {
            BeginEvade();
        }
    }
    // 平時の移動先を返す。移動先がない（待機、地点で待っている）ときはfalse
    private bool TryGetRoutineDestination(out Vector3 dest)
    {
        dest = Vector3.zero;
        if (routine != Routine.Patrol || waypoints == null || waypoints.Length == 0) return false;

        Transform wp = waypoints[waypointIndex];
        if (wp == null)
        {
            AdvanceWaypoint();
            return false;
        }

        Vector3 to = wp.position - transform.position;
        to.y = 0f;

        if (to.magnitude <= routineArriveDistance)
        {
            // 到着：待ってから、次の地点へ
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitAtWaypoint)
            {
                waitTimer = 0f;
                AdvanceWaypoint();
            }
            return false;
        }

        waitTimer = 0f;
        dest = wp.position;
        return true;
    }

    private void AdvanceWaypoint()
    {
        switch (patrolMode)
        {
            case PatrolMode.Loop:
                waypointIndex = (waypointIndex + 1) % waypoints.Length;
                break;

            case PatrolMode.PingPong:
                if (waypoints.Length <= 1)
                {
                    break;
                }

                waypointIndex += patrolForward ? 1 : -1;
                
                if (waypointIndex >= waypoints.Length - 1)
                {
                    waypointIndex = waypoints.Length - 1;
                    patrolForward = false;
                }
                else if (waypointIndex <= 0)
                {
                    waypointIndex = 0;
                    patrolForward = true;
                }
                break;

            case PatrolMode.Once:
                if (waypointIndex >= waypoints.Length - 1) routine = Routine.Hold;
                else waypointIndex++;
                break;
        }
    }

    // TriggerZoneなどから呼ぶ（Inspectorで割り当て可能）
    public void BeginPatrol()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        routine = Routine.Patrol;
        waitTimer = 0f;
    }

    public void StopPatrol()
    {
        routine = Routine.Hold;
    }

    // 地点の確認用：敵を選択すると、シーンビューに巡回ルートが出る
    void OnDrawGizmosSelected()
    {
        if (waypoints == null) return;

        Gizmos.color = Color.cyan;
        
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;

            Gizmos.DrawWireSphere(waypoints[i].position, 1.5f);
            if (i + 1 < waypoints.Length && waypoints[i + 1] != null)
            {
                Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
            }
        }
    }

    // 状態に応じて、車長がどこを見るかを決める
    private void UpdateCommander()
    {
        if (commander == null) return;

        switch (state)
        {
            case AIState.Idle:
                commander.SetScan();
                break;

            case AIState.Alert:
                // 被弾直後は撃たれた方向を見る。見つからなければ全周警戒
                if (alertTimer < alertLookTime)
                {
                    commander.SetLookDirection(alertDirection);
                }
                else
                {
                    commander.SetFullScan();
                }
                break;

            case AIState.Search:
                // 見失った位置を見る。見つからなければ全周警戒
                if (memory != null && searchTimer < alertLookTime && memory.TryGetAimPosition(out Vector3 p))
                {
                    commander.SetLookAt(p);
                }
                else
                {
                    commander.SetFullScan();
                }
                break;

            case AIState.Engage:
                // 交戦中は、目標から目を離さない
                if (memory != null && memory.TryGetAimPosition(out Vector3 q))
                {
                    commander.SetLookAt(q);
                }
                else
                {
                    commander.SetScan();
                }
                break;
        }
    }

    // 砲手が目標を捉えている時間を数える。一瞬の見失いでは、リセットしない
    private void UpdateGunnerLock()
    {
        bool sees = gunnerSensor != null ? gunnerSensor.canSee
                                         : (vision != null && vision.canSee);    // 砲手のセンサーがなければ車長で代用

        if (sees)
        {
            gunnerLockTimer += Time.deltaTime;
            gunnerLostTimer = 0f;
        }
        else
        {
            gunnerLostTimer += Time.deltaTime;
            if (gunnerLostTimer > gunnerLockGrace) gunnerLockTimer = 0f;
        }
    }

    private bool ShouldHold(Vector3 targetPos)
    {
        float dist = Vector3.Distance(transform.position, targetPos);
        bool lineClear = vision != null && vision.canSee;

        if (lineClear)
        {
            noLineTimer = 0f;
        }
        else
        {
            noLineTimer += Time.deltaTime;
        }

        if (!holding)
        {
            if (lineClear && dist <= maxFireDistance * holdRangeRatio) holding = true;
        }
        else
        {
            if (noLineTimer >= holdLostSightTime || dist > maxFireDistance * holdResumeRatio) holding = false;
        }
        return holding;
    }

    // 目標の方向に直角の横へ動く。到達できて、射程内で、近すぎない点を探す
    private bool TryPickRelocatePoint(Vector3 targetPos, out Vector3 point)
    {
        point = Vector3.zero;
        Vector3 toTarget = targetPos - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 1f) return false;

        Vector3 right = Vector3.Cross(Vector3.up, toTarget.normalized);
        float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < 4; i++)
        {
            float s = (i % 2 == 0) ? side : -side;               // 両側を試す
            float dist = relocateDistance * (i < 2 ? 1f : 0.5f);  // だめなら、近い距離も試す
            Vector3 cand = transform.position + right * s * dist;

            if (!driver.ClampToMesh(cand, out Vector3 snapped, 8f)) continue;
            if (!driver.IsReachable(transform.position, snapped)) continue;

            float d = Vector3.Distance(snapped, targetPos);
            if (d > maxFireDistance * holdRangeRatio || d < safeDistance * 2f) continue;

            point = snapped;
            return true;
        }
        return false;
    }

    // 撃った直後に呼ぶ。装填の間に、横へ動き出す
    // 撃った直後に呼ぶ。遮蔽へ退避する。遮蔽がなければ、横へ動く
    private void BeginRetreat()
    {
        if (engageStyle != EngageStyle.StopAndShoot) return;
        if (memory == null || !memory.TryGetAimPosition(out Vector3 tp)) return;

        holding = false;

        if (TryFindSpot(SpotKind.Cover, tp, out Vector3 cover))
        {
            phaseDest = cover;
            phase = EngagePhase.Retreat;
        }
        else if (TryPickBackoffPoint(tp, out Vector3 p))
        {
            phaseDest = p;
            phase = EngagePhase.Relocate;
        }
        else
        {
            return;    // どちらも見つからない：その場で撃ち続ける
        }

        phaseTimer = 0f;
        driver.ResetPath();
    }

    // 隠れていた状態から、射撃位置へ出る。ハルダウンできる位置を優先する
    private void BeginAdvance(Vector3 targetPos)
    {
        advanceIsHullDown = false;
        Vector3 spot;

        if (TryFindSpot(SpotKind.HullDown, targetPos, out spot))
        {
            advanceIsHullDown = true;
        }
        else if (!TryFindSpot(SpotKind.Exposed, targetPos, out spot))
        {
            phase = EngagePhase.Hold;    // 位置が見つからない：普通の交戦（目標へ向かう）に戻る
            return;
        }

        phaseDest = spot;
        phase = EngagePhase.Advance;
        phaseTimer = 0f;
        driver.ResetPath();
    }

    // 遮蔽判定：fromからtoの間に、目標以外のものがあれば、遮られている
    private bool IsBlocked(Vector3 from, Vector3 to, Transform targetRoot)
    {
        if (Physics.Linecast(from, to, out RaycastHit hit, coverRayMask, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.transform.root != targetRoot;
        }
        return false;
    }

    // 周囲のNavMesh上の候補点を調べて、条件に合う、近くて到達できる点を返す
    //  Cover    : 車体も砲塔も、目標から見えない
    //  HullDown : 砲塔は目標が見えるが、車体は隠れる（稜線の陰から砲塔だけ出す）
    //  Exposed  : 車体も砲塔も見える（普通の射撃位置）
    private bool TryFindSpot(SpotKind kind, Vector3 targetPos, out Vector3 spot, float[] radii = null)
    {
        spot = Vector3.zero;
        if (driver == null || vision == null || vision.Target == null) return false;

        Transform targetRoot = vision.Target.root;
        Vector3 origin = transform.position;
        spotBuffer.Clear();

        foreach (float radius in (radii ?? spotRadii))
        {
            for (int a = 0; a < 16; a++)
            {
                float ang = a * 22.5f * Mathf.Deg2Rad;
                Vector3 cand = origin + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * radius;
                if (!driver.ClampToMesh(cand, out Vector3 p, 6f)) continue;

                float dist = Vector3.Distance(p, targetPos);
                if (dist < safeDistance * 2f) continue;
                if (kind != SpotKind.Cover && dist > maxFireDistance * holdRangeRatio) continue;

                bool hullBlocked = IsBlocked(p + Vector3.up * hullHeight, targetPos, targetRoot);
                bool turretBlocked = IsBlocked(p + Vector3.up * turretHeight, targetPos, targetRoot);

                bool ok;
                switch (kind)
                {
                    case SpotKind.Cover: ok = hullBlocked && turretBlocked; break;
                    case SpotKind.HullDown: ok = hullBlocked && !turretBlocked; break;
                    default: ok = !hullBlocked && !turretBlocked; break;
                }
                if (!ok) continue;
                if (kind != SpotKind.Cover && !AimFeasibleAt(p, targetPos, aimSpotMargin)) continue;    // ハルダウン・射撃位置は、撃てる位置だけ

                spotBuffer.Add(new Spot { pos = p, cost = (p - origin).sqrMagnitude });
            }
        }

        if (spotBuffer.Count == 0) return false;
        spotBuffer.Sort((s1, s2) => s1.cost.CompareTo(s2.cost));    // 近い順

        // 近い方から数点だけ、実際に到達できるかを確認する
        int tries = Mathf.Min(3, spotBuffer.Count);
        for (int i = 0; i < tries; i++)
        {
            if (driver.IsReachable(origin, spotBuffer[i].pos))
            {
                spot = spotBuffer[i].pos;
                return true;
            }
        }
        return false;
    }

    private void DriveTo(Vector3 dest, float speedRatio, bool allowReverse = false)
    {
        driver.Drive(vehicleData, currentSpeed, dest, 2f, speedRatio, out float x, out float z, allowReverse);
        MoveTank(x, z);
    }

    // 交戦中の、停止射撃以外の動き。動きを出したらtrue（呼び出し側はreturnする）
    private bool HandleEngagePhase(Vector3 targetPos)
    {
        if (phase == EngagePhase.Hold) return false;
        if (state != AIState.Engage && phase != EngagePhase.Evade) return false;

        phaseTimer += Time.deltaTime;
        bool canSee = vision != null && vision.canSee;
        bool reloading = shooter.IsReloading();

        Vector3 toDest = phaseDest - transform.position;
        toDest.y = 0f;
        bool arrived = toDest.magnitude <= relocateArriveDistance;

        Debug.DrawLine(transform.position + Vector3.up * 2f, phaseDest + Vector3.up * 2f, Color.cyan);

        switch (phase)
        {
            case EngagePhase.Relocate:
                if (arrived || (!reloading && canSee) || phaseTimer >= relocateMaxTime)
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                DriveTo(phaseDest, relocateSpeedRatio, true);    // Relocate
                return true;

            case EngagePhase.Retreat:
                if (arrived)
                {
                    phase = EngagePhase.Cover;
                    phaseTimer = 0f;
                    coverWait = UnityEngine.Random.Range(coverWaitMin, coverWaitMax);
                    return false;
                }
                if (phaseTimer >= retreatMaxTime)
                {
                    phase = EngagePhase.Hold;    // 間に合わなかった：その場で応戦
                    return false;
                }
                DriveTo(phaseDest, retreatSpeedRatio, true);     // Retreat
                return true;

            case EngagePhase.Cover:
                // 装填済みで、相手が見えたら、すぐ撃つ
                if (!reloading && canSee)
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                // 装填が終わって、少し待ったら、再進出
                if (!reloading && phaseTimer >= coverWait)
                {
                    BeginAdvance(targetPos);
                    return false;
                }
                driver.ResetPath();
                MoveTank(0f, 0f, true);    // 隠れて待つ（強くブレーキ）
                return true;

            case EngagePhase.Advance:
                if (arrived || phaseTimer >= advanceMaxTime)
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                // ハルダウン位置を目指しているとき以外は、射線が通ったらその場で止まって撃つ
                if (!advanceIsHullDown && canSee
                    && Vector3.Distance(transform.position, targetPos) <= maxFireDistance * holdRangeRatio)
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                DriveTo(phaseDest, advanceSpeedRatio, true);     // Advance
                return true;

            case EngagePhase.Evade:
                if (arrived || phaseTimer >= evadeMaxTime)
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                DriveTo(phaseDest, evadeSpeedRatio, true);    // 近ければ後退も使う
                return true;

            case EngagePhase.Reaim:
                // 撃てる状態になった、着いた、時間切れのいずれかで終わる（0.5秒は、移動直後のぶれを避ける）
                if (arrived || phaseTimer >= reaimMaxTime || (phaseTimer > 0.5f && !aimOutOfLimits && canSee))
                {
                    phase = EngagePhase.Hold;
                    return false;
                }
                DriveTo(phaseDest, reaimSpeedRatio, true);
                return true;

            case EngagePhase.Rout:
                if (arrived || phaseTimer >= routMaxTime)
                {
                    phase = EngagePhase.Cover;     // 隠れて、長めに待つ
                    phaseTimer = 0f;
                    coverWait = routWaitTime;
                    aimFailCount = 0;              // 次の交戦では、また最初から試す
                    aimChaseTried = false;
                    return false;
                }
                DriveTo(phaseDest, routSpeedRatio, true);
                return true;
        }
        return false;
    }

    // 撃たれた方向（脅威の方向）からの射線を遮る位置を探す。
    // 撃った相手の位置は不明なので、方向だけで判定する
    private bool TryFindCoverFromDirection(Vector3 threatDir, out Vector3 spot)
    {
        spot = Vector3.zero;
        if (driver == null) return false;

        Vector3 origin = transform.position;
        spotBuffer.Clear();

        foreach (float radius in spotRadii)
        {
            for (int a = 0; a < 16; a++)
            {
                float ang = a * 22.5f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                if (Vector3.Dot(dir, threatDir) > 0.3f) continue;    // 撃ってきた方へは動かない

                if (!driver.ClampToMesh(origin + dir * radius, out Vector3 p, 6f)) continue;

                Vector3 hullPt = p + Vector3.up * hullHeight;
                Vector3 turretPt = p + Vector3.up * turretHeight;
                bool hullBlocked = IsBlocked(hullPt, hullPt + threatDir * evadeAssumedRange, null);
                bool turretBlocked = IsBlocked(turretPt, turretPt + threatDir * evadeAssumedRange, null);
                if (!(hullBlocked && turretBlocked)) continue;

                spotBuffer.Add(new Spot { pos = p, cost = (p - origin).sqrMagnitude });
            }
        }

        if (spotBuffer.Count == 0) return false;
        spotBuffer.Sort((s1, s2) => s1.cost.CompareTo(s2.cost));

        int tries = Mathf.Min(3, spotBuffer.Count);
        for (int i = 0; i < tries; i++)
        {
            if (driver.IsReachable(origin, spotBuffer[i].pos))
            {
                spot = spotBuffer[i].pos;
                return true;
            }
        }
        return false;
    }

    // 撃たれた方向から外れる位置へ動き出す。遮蔽がなければ、斜めにずれる
    private void BeginEvade()
    {
        if (driver == null) return;

        Vector3 threat = alertDirection;    // 水平で、正規化済み

        if (!TryFindCoverFromDirection(threat, out Vector3 dest))
        {
            Vector3 assumedShooter = transform.position + threat * evadeAssumedRange;
            if (!TryPickRelocatePoint(assumedShooter, out dest)) return;    // どちらも見つからない：動かない
        }

        phaseDest = dest;
        phase = EngagePhase.Evade;
        phaseTimer = 0f;
        holding = false;
        nextEvadeTime = Time.time + evadeCooldown;
        driver.ResetPath();
    }

    // 目標の方向へ車体を向けるための旋回入力。許容角度以内なら0
    private float HullFacingInput(Vector3 worldPos)
    {
        Vector3 to = worldPos - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 1f) return 0f;

        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        float angle = Vector3.SignedAngle(fwd, to, Vector3.up);    // 右が+
        if (Mathf.Abs(angle) <= hullFacingTolerance) return 0f;
        return Mathf.Clamp(angle / 45f, -1f, 1f);
    }

    // 遮蔽がない時の退避点。敵と反対側（後ろ）へ、まっすぐ下がれる点を探す
    private bool TryPickBackoffPoint(Vector3 threatPos, out Vector3 point, bool requireAim = true)
    {
        point = Vector3.zero;
        Vector3 away = transform.position - threatPos;
        away.y = 0f;
        if (away.sqrMagnitude < 1f) return false;
        away.Normalize();

        float nowDist = Vector3.Distance(transform.position, threatPos);

        // 真後ろから試して、左右に振る（0, +15, -15, +30, -30 度）
        for (int i = 0; i < 5; i++)
        {
            float a = (i == 0) ? 0f : ((i + 1) / 2) * (backoffConeAngle * 0.5f) * (i % 2 == 1 ? 1f : -1f);
            Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * away;

            // 遠い点を先に、だめなら近い点
            for (int k = 0; k < 2; k++)
            {
                float d = backoffDistance * (k == 0 ? 1f : 0.5f);
                Vector3 cand = transform.position + dir * d;

                if (!driver.ClampToMesh(cand, out Vector3 snapped, 6f)) continue;

                Vector3 shift = snapped - cand;
                shift.y = 0f;
                if (shift.magnitude > 4f) continue;                                  // 補正で大きくずれる点は、後ろではない
                if (!driver.IsStraightWalkable(transform.position, snapped)) continue;    // まっすぐ行けない点は使わない

                float dist = Vector3.Distance(snapped, threatPos);
                if (dist < nowDist) continue;                                         // 敵に近づく点は使わない
                // 敗走では、射程と撃てるかを問わない
                if (requireAim)
                {
                    if (dist > maxFireDistance * holdRangeRatio) continue;                // 射程から外れる点は使わない

                    if (!AimFeasibleAt(snapped, threatPos, aimSpotMargin)) continue;    // ハルダウン・射撃位置は、撃てる位置だけ
                }
                point = snapped;
                return true;
            }
        }
        return false;
    }

    // pos から目標を撃つ場合に、砲身に必要な上下角（度、上向きが正）。出せなければ false
    private bool TryGetRequiredElevationAt(Vector3 pos, Vector3 targetPos, out float elevation)
    {
        elevation = 0f;
        Vector3 to = targetPos - pos;
        to.y = 0f;
        if (to.magnitude < 1f) return false;
        Vector3 bearing = to.normalized;

        // 砲身の付け根の高さと、付け根から砲口までの長さ
        float trunnionHeight = barrel.transform.position.y - transform.position.y;
        float barrelLength = Vector3.Distance(barrel.transform.position, firePoint.transform.position);
        float speed = shooter.GetBulletSpeed();

        // 砲口の位置は砲身の角度で変わり、角度は砲口の位置で変わる。数回繰り返して収束させる
        float world = 0f;    // 水平から見た上向きの角度(ラジアン)
        for (int i = 0; i < 3; i++)
        {
            Vector3 dir = bearing * Mathf.Cos(world) + Vector3.up * Mathf.Sin(world);
            Vector3 muzzle = pos + Vector3.up * trunnionHeight + dir * barrelLength;
            Vector3 toT = targetPos - muzzle;
            float dist = new Vector2(toT.x, toT.z).magnitude;
            if (dist < 0.5f) return false;

            float? theta = CalculateFiringAngle(speed, toT.y, dist);
            if (!theta.HasValue) return false;
            world = theta.Value;
        }

        // その位置の地面の傾きから、車体の前後の傾き（鼻上がりが正）を推定する
        float pitch = 0f;
        if (Physics.Raycast(pos + Vector3.up * vehicleData.groundCheckOffset, Vector3.down, out RaycastHit hit,
                            vehicleData.groundCheckDistance, coverRayMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 tangent = Vector3.ProjectOnPlane(bearing, hit.normal).normalized;
            pitch = Mathf.Asin(Mathf.Clamp(tangent.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        elevation = world * Mathf.Rad2Deg - pitch;
        return true;
    }

    private bool AimFeasibleAt(Vector3 pos, Vector3 targetPos, float margin)
    {
        if (!TryGetRequiredElevationAt(pos, targetPos, out float e)) return false;
        return e <= barrel.maxElevation - margin && e >= -(barrel.maxDepression - margin);
    }
    private void BeginReaim(Vector3 targetPos)
    {
        if (phase != EngagePhase.Hold || driver == null) return;

        if (aimFailCount >= maxReaimAttempts)
        {
            Debug.LogWarning($"[撃てる位置が見つからない] {name} 移動を{aimFailCount}回試した");
            EscalateAim(targetPos);
            return;
        }
        aimFailCount++;

        if (TryFindSpot(SpotKind.Exposed, targetPos, out Vector3 spot, reaimRadii)
            || TryFindSpot(SpotKind.HullDown, targetPos, out spot, reaimRadii))
        {
            phaseDest = spot;
            phase = EngagePhase.Reaim;
            phaseTimer = 0f;
            holding = false;
            driver.ResetPath();
        }
    }

    private void EscalateAim(Vector3 targetPos)
    {
        Vector3 d = targetPos - transform.position;
        d.y = 0f;

        if (d.magnitude >= aimChaseMinDistance && !aimChaseTried)
        {
            aimChaseTried = true;
            chaseUntil = Time.time + aimChaseTime;    // この間は、停止射撃をせず、目標へ近づく
            Debug.Log($"[詰める] {name} 距離={d.magnitude:F0}m");
            holding = false;
            driver.ResetPath();
            return;
        }
        BeginRout(targetPos);
    }

    private void BeginRout(Vector3 threatPos)
    {
        Vector3 dest;
        if (!TryFindSpot(SpotKind.Cover, threatPos, out dest, routRadii)
            && !TryPickBackoffPoint(threatPos, out dest, false))
        {
            Debug.LogWarning($"[敗走先なし] {name}");
            return;    // どこにも行けない：その場にとどまる
        }

        phaseDest = dest;
        phase = EngagePhase.Rout;
        phaseTimer = 0f;
        holding = false;
        chaseUntil = 0f;
        driver.ResetPath();
    }

    private float stuckTimer = 0f;
    private void LogStuck(float x, float z, bool hasDest, Vector3 dest)
    {
        if (!hasDest || Mathf.Abs(currentSpeed) > 0.5f) { stuckTimer = 0f; return; }
        stuckTimer += Time.fixedDeltaTime;
        if (stuckTimer < 3f) return;
        stuckTimer = 0f;   // 3秒ごとに出力
        Vector3 d = dest - transform.position; d.y = 0f;
        Debug.LogWarning($"[停止] {name} state={state} phase={phase} holding={holding} brake={isBraking} " +
                         $"命令 x={x:F2} z={z:F2} 速度={currentSpeed:F2} 目的地まで={d.magnitude:F1}m 部分経路={driver.isPartial}" + 
                         $" | {driver.DebugInfo()}");
    }
}
