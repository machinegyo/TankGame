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

    // プレイヤー用
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    // NPC用
    private bool hasAim = false;
    private Vector3 aimPosition;

    void Start()
    {
        tank = GetComponentInParent<TankController>();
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

        // ワールド座標でターゲットへの方向を計算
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
