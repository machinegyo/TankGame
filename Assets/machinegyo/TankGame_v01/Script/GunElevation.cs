using UnityEngine;

// 上下に動く機構。誰が操作しているかは知らず、指示されたとおりに動く
public class GunElevation : MonoBehaviour
{
    public float speed = 100.0f;
    public float maxElevation = 25.0f;   // 仰角上限（度）
    public float maxDepression = 10.0f;  // 俯角下限（度）

    // 以前の照準点用の設定(今は未使用)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    private bool hasAim = false;
    private Vector3 aimPosition;

    void Start()
    {
        SetAimPosition(transform.position + transform.forward * 1000f);    // 初期目標の設定
    }

    void FixedUpdate()
    {
        if (hasAim) RotateToward(aimPosition);
        ClampBarrelAngle();
    }

    // 手動で動かす。FixedUpdate から毎回呼ぶ
    public void RotateManually(float input)
    {
        hasAim = false;
        float x = transform.localEulerAngles.x;
        if (x > 180f) x -= 360f;
        transform.localEulerAngles = new Vector3(x - input * Time.deltaTime * speed * 0.01f, 0f, 0f);
        ClampBarrelAngle();
    }

    private void RotateToward(Vector3 position)
    {
        // ワールド座標でターゲットへの方向を計算
        Vector3 worldDirection = (position - transform.position).normalized;

        // 親オブジェクト（砲塔）のローカル空間に変換
        Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

        // X軸の角度のみ使用（上下角度）
        float targetAngle = Mathf.Atan2(-localDirection.y, localDirection.z) * Mathf.Rad2Deg;

        float currentX = transform.localEulerAngles.x;
        if (currentX > 180f) currentX -= 360f;

        float newX = Mathf.MoveTowardsAngle(currentX, targetAngle, speed * Time.deltaTime);
        transform.localEulerAngles = new Vector3(newX, 0f, 0f);
    }

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        hasAim = true;
    }

    // 現在の角度
    public Quaternion GetBarrelRotation()
    {
        return transform.rotation;
    }

    //仰角・俯角制限
    private void ClampBarrelAngle()
    {
        float x = transform.localEulerAngles.x;
        if (x > 180f) x -= 360f;          // 350° → -10° に変換

        // 仰角（上）は -maxElevation、俯角（下）は +maxDepression
        x = Mathf.Clamp(x, -maxElevation, maxDepression);

        transform.localEulerAngles = new Vector3(x, 0, 0);
    }

    // 目標の方向が、仰角・俯角の範囲に入っているか（砲塔のローカルで判定）
    // localAngle: 負=上向き(仰角)、正=下向き(俯角)
    public bool IsDirectionWithinLimits(Vector3 worldDirection, float margin, out float localAngle)
    {
        Vector3 local = transform.parent.InverseTransformDirection(worldDirection.normalized);
        localAngle = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
        return localAngle >= -(maxElevation - margin) && localAngle <= (maxDepression - margin);
    }
}
