using System;   
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEditor.PlayerSettings;
using UnityEngine.UIElements;
using UnityEngine.AI;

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
    public float tankSpeed = 15.0f;         　// 最高速度
    private float currentSpeed = 0f;        　// 現在の速度
    public float acceleration = 5.0f;       　// 加速度
    public float deceleration = 8.0f;       　// 減速度
    public float maxClimbAngle = 35.0f;     　// 登坂限界角度
    public float minSpeedMultiplier = 0.05f;　// 登坂限界時でも出せる速度（0.05fで5%）
    public float slopeSpeedBoost = 0.5f;    　// 下り加速の強さ
    public float tankRotateSpeed = 80.0f;　　 // 最高旋回速度
    public float speedTurndecelerationRate = 0.5f; // 前進速度が出ているときの旋回減速比率
    public float hitPoint = 100.0f;

    public float sphearCastRadius = 0.2f;       // 地形の法線取得時に使用（Sphearにしたのは細かい凹凸でもスムーズになりそう）
    public float huggingRotateSpeed = 0.1f;     // 地形追従時の回転速度
    public float hoverHeight = 0.1f;            // 地形から浮く距離
    public float groundCheckOffset = 2.0f;      // 地形判定用レイの上方向へのオフセット
    public float groundCheckDistance = 10.0f;   // 地形判定用レイの下方向へのレイの長さ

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

    // プレイヤー用
    private bool isFiringButton = false;  // Input用フラグ

    // Input System用
    private Vector2 moveInput = Vector2.zero;
    private UnityEngine.InputSystem.PlayerInput playerInput;
    private void Awake()
    {
        // PlayerInput コンポーネントは同 GameObject にアタッチしておく
        playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
    }
    void Start()
    {
        barrel = GetComponentInChildren<MoveBarrel>();
        shooter = new Shooter(bulletPrefab, firePoint);
        shooter.SetBulletType("75mm");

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
        }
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

    
    protected virtual void HandlePlayerMovement()
    {
        float x = moveInput.x;   // 旋回 (A/D)
        float z = moveInput.y;   // 前後 (W/S)

        if (isFiringButton)
        {
            if (shooter.Fire())    // 発射
            {
                GameManager.instance.shotCount++;   // 発射数カウント
            }
        }
        shooter.Update();

        // 旋回（速度が出ているときの旋回はゆっくり）
        float speedRatio = Mathf.Abs(currentSpeed) / tankSpeed;
        float currentRotateSpeed = tankRotateSpeed * (1f - speedRatio * speedTurndecelerationRate);
        Quaternion TurnedRotation = transform.rotation * Quaternion.Euler(Vector3.up * x * currentRotateSpeed * Time.deltaTime);

        // 地形の法線に合わせる
        int layerMask = ~LayerMask.GetMask("Vehicle");
        RaycastHit hitvalue;
        if (Physics.SphereCast(transform.position + Vector3.up * groundCheckOffset, sphearCastRadius, Vector3.down, out hitvalue, groundCheckDistance, layerMask))
        {
            lastHitNormal = hitvalue.normal;    // 法線を保存
            Debug.DrawRay(hitvalue.point, hitvalue.normal * 3f, Color.red);

            Vector3 newForward = Vector3.ProjectOnPlane(TurnedRotation * Vector3.forward, hitvalue.normal).normalized;
            Quaternion huggedRotation = Quaternion.LookRotation(newForward, hitvalue.normal);
            Quaternion finalRotation = Quaternion.Slerp(TurnedRotation, huggedRotation, huggingRotateSpeed);
            transform.rotation = finalRotation;
        }   
        else
        {
            transform.rotation = TurnedRotation;
        }

        // 斜度から最高速度を計算
        float slope = Vector3.Angle(lastHitNormal, Vector3.up);

        // 前進方向が下り坂かどうか判定（前進・後退を考慮）
        //Vector3 moveDirection = z >= 0f ? transform.forward : -transform.forward;
        Vector3 moveDirection = currentSpeed >= 0f ? transform.forward : -transform.forward;
        float downhillFactor = Vector3.Dot(moveDirection, Vector3.down);
        float slopeMultiplier;
        // 下りならdownhillFactorがプラス、上りならマイナス
        if (downhillFactor > 0f)
        {
            // 下り：速度が増す
            slopeMultiplier = 1f + downhillFactor * slopeSpeedBoost;
        }
        else
        {
            // 上り：速度が落ちる
            slopeMultiplier = Mathf.Max(minSpeedMultiplier, 1f - Mathf.Clamp01(slope / maxClimbAngle));
        }
        float targetSpeed = tankSpeed * slopeMultiplier * z;

        // 加速・減速
        if (z != 0f)
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);
        }
        else
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.deltaTime);
        }

        // 前後移動
        Vector3 wantedPosition = transform.position + (transform.forward * currentSpeed * Time.deltaTime);

        // 地形の高さに合わせる
        wantedPosition.y = Terrain.activeTerrain.SampleHeight(wantedPosition) + hoverHeight;    // 移動先の座標を利用して地形から一定の高さを確保
        transform.position = wantedPosition;

        // レティクルの先の座標を取得
        Vector3 lookAtPos = TpsCamera.tpsCamera.GetLookAtPos(sphearCastRadius, 3000.0f);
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
        //Debug.Log("theta(度): " + Mathf.Rad2Deg * theta + " 距離: " + targetDistance + " 高さ: " + targetHeight + "targetDistance" + targetDistance);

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
        if (target != null)
        {
            if (CanFireAtTarget(target))
            {
                // Debug.Log("射撃可能");
                shooter.Fire();
            }
            shooter.Update();

            //Vector3 targetDirection = (target.position - transform.position).normalized;    // 自身から目標への方向ベクトル
            Vector3 targetDirection = Vector3.zero;
            if (navAgent != null && navAgent.isOnNavMesh)
            {
                // エージェントの目的地をプレイヤーに設定
                navAgent.SetDestination(target.position);

                // 高度（Y軸）の差で旋回が狂うのを防ぐため、水平ベクトルにする
                Vector3 agentPosHorizontal = new Vector3(navAgent.nextPosition.x, 0, navAgent.nextPosition.z);
                Vector3 tankPosHorizontal = new Vector3(transform.position.x, 0, transform.position.z);

                if (Vector3.Distance(agentPosHorizontal, tankPosHorizontal) > agentDistanceThreshold)
                {
                    targetDirection = (agentPosHorizontal - tankPosHorizontal).normalized;
                }
            }
            Debug.DrawRay(navAgent.nextPosition, Vector3.up * 4f, Color.yellow);

            // 目標が左右どちらにあるか判断
            Vector3 separationDirection = CalculateSeparationDirection();                   // 分離ベクトル
            Vector3 finalDirection = (targetDirection + separationDirection).normalized;
            float crossProductLR = Vector3.Cross(transform.forward, finalDirection).y;        // 自身の前方ベクトルと移動方向の外積で左右判断
            // if (crossProductLR > 0.0f)
            // {
            //     // 目標は右側にある
            //     Debug.Log("Target is on the right side.");
            // }
            // else if (crossProductLR < 0.0f)
            // {
            //     // 目標は左側にある
            //     Debug.Log("Target is on the left side.");
            // }
            // else
            // {
            //     // 目標は前後にある
            //     Debug.Log("Target is in front or back.");
            // }

            // 目標が前後どちらにあるか判断
            float crossProductFB = Vector3.Cross(-(transform.right), finalDirection).y;  // 自身の横方向ベクトルと移動方向の外積で前後判断
            crossProductFB = Mathf.Clamp(crossProductFB, -1.0f, 1.0f);  // 正規化
            //if (Mathf.Abs(crossProductFB) < 0.5f)
            //{
            //    crossProductFB = 0f;
            //}

            // if (crossProductFB > 0.0f)
            // {
            //     // 目標は後ろ側にある
            //     Debug.Log("Target is in back." + crossProductFB);
            // }
            // else if (crossProductFB < 0.0f)
            // {
            //     // 目標は前側にある
            //     Debug.Log("Target is in front." + crossProductFB);
            // }
            // else
            // {
            //     // 目標は真横にある
            //     Debug.Log("Target is on the side." + crossProductFB);
            // }

            // 旋回（速度が出ているときの旋回はゆっくり）
            float speedRatio = Mathf.Abs(currentSpeed) / tankSpeed;
            float currentRotateSpeed = tankRotateSpeed * (1f - speedRatio * speedTurndecelerationRate);
            Quaternion TurnedRotation = transform.rotation * Quaternion.Euler(Vector3.up * crossProductLR * currentRotateSpeed * Time.deltaTime);

            // 地形の法線に合わせる
            int layerMask = ~LayerMask.GetMask("Vehicle");
            RaycastHit hitvalue;
            if (Physics.SphereCast(transform.position + Vector3.up * groundCheckOffset, sphearCastRadius, Vector3.down, out hitvalue, groundCheckDistance, layerMask))
            {
                lastHitNormal = hitvalue.normal;    // 法線を保存
                Debug.DrawRay(hitvalue.point, hitvalue.normal * 3f, Color.red);

                Vector3 newForward = Vector3.ProjectOnPlane(TurnedRotation * Vector3.forward, hitvalue.normal).normalized;
                Quaternion huggedRotation = Quaternion.LookRotation(newForward, hitvalue.normal);
                Quaternion finalRotation = Quaternion.Slerp(TurnedRotation, huggedRotation, huggingRotateSpeed);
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
                slopeMultiplier = 1f + downhillFactor * slopeSpeedBoost;
            }
            else
            {
                // 上り：速度が落ちる
                slopeMultiplier = Mathf.Max(minSpeedMultiplier, 1f - Mathf.Clamp01(slope / maxClimbAngle));
            }
            float targetSpeed = tankSpeed * slopeMultiplier * crossProductFB;

            // 目標との距離に応じて近づくか離れるかを決める
            float distanceToTarget = Vector3.Distance(transform.position, navAgent.nextPosition); // 目標までの距離を計算

            float z;    // プレイヤーのキー入力の代わり
            if (distanceToTarget < safeDistance)
            {
                // 近づきすぎたら離れる
                z = -1.0f;
                targetSpeed *= z;    // targetSpeed反転
                
            }
            else if (distanceToTarget > stopDistance)
            {
                // 離れすぎたら近づく
                z = 1;
                // targetSpeedそのまま
            }
            else
            {
                // 移動しない
                z = 0f;
            }
            // 加速・減速
            if (z != 0f)
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);
            }
            else
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.deltaTime);
            }
            Debug.Log("z: " + z);

            // 前後移動
            Vector3 wantedPosition = transform.position + (transform.forward * z * currentSpeed * Time.deltaTime);

            // 地形の高さに合わせる
            wantedPosition.y = Terrain.activeTerrain.SampleHeight(wantedPosition) + hoverHeight;    // 移動先の座標を利用して地形から一定の高さを確保
            transform.position = wantedPosition;


            // 移動目標の位置が変わったら新しい位置を保存
            if (target.position != lastTargetPosition)
            {
                lastTargetPosition = target.position;
            }

            if (navAgent != null && navAgent.isOnNavMesh)
            {
                float currentLeadDistance = Vector3.Distance(navAgent.nextPosition, transform.position);
                // エージェントが離れすぎたら呼び戻す
                if (currentLeadDistance > maxAgentLeadDistance)
                {
                    navAgent.nextPosition = transform.position;
                }

                // 時間が経過しすぎたら呼び戻す
                agentAwayTimer += Time.deltaTime;
                if (agentAwayTimer >= agentpullbackTime)
                {
                    navAgent.nextPosition = transform.position;
                    agentAwayTimer = 0f;
                }
            }
        }
    }

    private bool CanFireAtTarget(Transform target)
    {
        // 射撃可能な範囲内にターゲットがいる場合弾道を計算して射撃可能かどうかを判定して射撃できるかを返す
        // 1. 範囲外か判定
        float distanceToTarget = Vector3.Distance(transform.position, target.position);
        if (distanceToTarget > maxFireDistance)
        {
            return false;
        }

        // 2.弾道計算できるかを判定
        float bulletSpeed = shooter.GetBulletSpeed();
        float targetHeight = target.position.y - transform.position.y;
        Vector3 horizontalDir = new Vector3(
                target.position.x - firePoint.transform.position.x,
                0,
                target.position.z - firePoint.transform.position.z);    // 水平距離のみ
        float targetDistance = horizontalDir.magnitude;
        float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, targetDistance);
        if (theta.HasValue == false)
        {
            return false;
        }

        // Quaternion.AngleAxisで水平方向にthetaの仰角をつける
        Vector3 aimDirection = horizontalDir.normalized;
        aimDirection = Quaternion.AngleAxis(Mathf.Rad2Deg * (float)theta, Vector3.Cross(aimDirection, Vector3.up)) * aimDirection;
        barrel.SetTargetPosition(firePoint.transform.position + aimDirection * 1000f);    // firePointPos + aimDirection * 1000fをワールド座標としてSetTargetPositionに渡す

        // 3. 現在の砲身角度と比較して近似しているかを判定
        if (AreVectorsApproximatelyEqual(aimDirection, barrel.transform.forward) == false)
        {
            return false;
        }

        // 4. ターゲットとの間に障害物があるかを判定
        RaycastHit hit;
        if (Physics.Raycast(transform.position, target.position - transform.position, out hit, distanceToTarget))
        {
            if (hit.transform.CompareTag("Player") == false)
            {
                return false;
            }
        }

        // 5. すべての条件をクリアしたため射撃可能
        return true;
    }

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
            Debug.Log("解が存在しません");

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

    private Vector3 CalculateSeparationDirection()
    {
        Vector3 separationDirection = Vector3.zero;
        Collider[] colliders = Physics.OverlapSphere(transform.position, separationRadius);
        foreach (Collider collider in colliders)
        {
            if (collider.gameObject != gameObject)
            {
                Vector3 separationVector = transform.position - collider.transform.position;
                float separationDistance = separationVector.magnitude;

                // 分離距離内にある場合、遠ざかる方向ベクトルを加算
                if (separationDistance < separationDistanceThreshold)
                {
                     float normalizedDistance = 1 - (separationDistance / separationDistanceThreshold); // 距離が近い程強く分離させる
                    separationDirection += separationVector.normalized;
                }
            }
        }

        separationDirection.Normalize();

        return separationDirection;
    }

    // 弾によるダメージ
    public void OnBulletHit(float damage)
    {
        hitPoint -= damage; // ヒットポイントを減らす

        if (hitPoint <= 0)
        {
            // 破壊
            Destroy(gameObject);
            Instantiate(particleObject, this.transform.position, Quaternion.identity);


            if (isPlayer)
            {
                GameManager.instance.Defeat();
            }
            else    
            {
                // 敵の撃破数を記録
                if (GameManager.instance != null)
                {
                    GameManager.instance.killCount++;
                }

                // プレイヤーではなかったらスポーンマネージャーに敵の破壊を通知する
                if (spawnManager != null)
                {
                    spawnManager.EnemyDestroyed();
                }
            }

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
}
