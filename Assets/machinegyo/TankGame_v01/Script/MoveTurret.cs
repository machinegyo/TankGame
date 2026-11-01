using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class MoveTurret : MonoBehaviour
{
    // 共通
    private TankController tank;
    private bool isPlayer => tank != null && tank.Control == TankController.ControlMode.Player;

    public float speed = 100.0f;
    Vector3 lastKnownPosition = Vector3.zero;
    Quaternion lookAtRotation;

    // プレイヤー用
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    // NPC用
    private Transform target = null;
    private bool hasAim = false;
    private Vector3 aimPosition;

    void Start()
    {
        tank = GetComponentInParent<TankController>();

        // NPCのターゲットとなるオブジェクトを取得し設定
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        SetTarget(playerObject);
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (isPlayer)
        {
            HandlePlayerTurretMovement();
        }
        else
        {
            HandleEnemyTurretMovement();
        }
    }

    protected virtual void HandlePlayerTurretMovement()
    {
        // スコープ時はマウスで直接回転
        if (TpsCamera.tpsCamera != null && TpsCamera.tpsCamera.isScoping)
        {
            float mouseX = Mouse.current.delta.x.ReadValue() * Time.deltaTime * speed * 0.01f;
            float scopeY = transform.localEulerAngles.y;
            if (scopeY > 180f) scopeY -= 360f;
            transform.localEulerAngles = new Vector3(0f, scopeY + mouseX, 0f);
            return;
        }

        Vector3 lookAtPos = TpsCamera.tpsCamera.GetLookAtPos(sphereCastRadius, maxDistance);

        // ワールド座標でターゲットへの方向を計算
        Vector3 worldDirection = (lookAtPos - transform.position).normalized;

        // 親オブジェクト（車体）のローカル空間に変換
        Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

        // Y軸の角度のみ使用（左右角度）
        float targetAngle = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;


        float currentY = transform.localEulerAngles.y;
        if (currentY > 180f)
        {
            currentY -= 360f;
        }

        float newY = Mathf.MoveTowardsAngle(currentY, targetAngle, speed * Time.deltaTime);
        transform.localEulerAngles = new Vector3(0f, newY, 0f);
    }

    protected virtual void HandleEnemyTurretMovement()
    {
        if (!hasAim) return;    // 狙う先がなければ、今の向きのまま

        //if (target != null)
        //{
        //    lastKnownPosition = target.transform.position;

        // ワールド座標でターゲットへの方向を計算
        //Vector3 worldDirection = (lastKnownPosition - transform.position).normalized;
        Vector3 worldDirection = (aimPosition - transform.position).normalized;

        // 親オブジェクト（車体）のローカル空間に変換
        Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

        // Y軸の角度のみ使用（左右角度）
        float targetAngle = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;

        float currentY = transform.localEulerAngles.y;
        if (currentY > 180f)
        {
            currentY -= 360f;
        }

        float newY = Mathf.MoveTowardsAngle(currentY, targetAngle, speed * Time.deltaTime);
        transform.localEulerAngles = new Vector3(0f, newY, 0f);

        //}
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

    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        hasAim = true;
    }

    public void ClearAim()
    {
        hasAim = false;
    }
}
