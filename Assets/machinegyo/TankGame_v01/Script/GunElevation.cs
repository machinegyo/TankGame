using UnityEngine;

// 上下に動く機構。誰が操作しているかは知らず、指示されたとおりに動く
// 砲身は砲塔とは別の Rigidbody にして、ジョイントの駆動で動かす(Transform は直接書き換えない)
public class GunElevation : MonoBehaviour
{
    public float maxElevation = 25.0f;   // 仰角上限（度）
    public float maxDepression = 10.0f;  // 俯角下限（度）

    // 以前の照準点用の設定(今は未使用)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    [Header("物理駆動")]
    public float acceleration = 180f;       // 俯仰の加速・減速(度/秒^2)
    public float manualSensitivity = 0.02f; // 手動操作: マウス移動量1あたりの角度(度)
    public float manualMaxLead = 10f;       // 手動操作: 目標角が今の向きより先行できる上限(度)
    public bool invertMotor = false;        // 目標と逆に動く場合はオン
    public bool invertLimits = false;       // 仰角と俯角の制限が逆になる場合はオン

    [Header("確認用(読み取り専用)")]
    public string dbgMode;
    public float dbgCurrent;    // 今の角度(度)
    public float dbgGoal;       // 目標の角度(度)
    public float dbgCommand;    // 指示している速度(度/秒)
    public float dbgActual;     // 実際の速度(度/秒)

    private enum Mode { Hold, Aim, Manual }
    private Mode mode = Mode.Hold;
    private Vector3 aimPosition;
    private float targetPitch;     // 砲塔から見た目標角(度)。負=上向き、正=下向き
    private float speed;           // 最高速度(度/秒)。VehicleData から読む
    private MountDriveData drive = new MountDriveData();    // VehicleData から読む
    private bool slipping;         // 抵抗に負けて回っている最中か
    private float commandSpeed;    // モーターに指示している速度(度/秒)

    private Rigidbody body;
    private Rigidbody mount;       // 砲塔(砲塔がない車両は車体)
    private ConfigurableJoint joint;

    [System.NonSerialized] public string dbgContact = "";    // 直前の物理ステップで触れた相手

    [System.NonSerialized] public string dbgContactLast = "";

    void OnCollisionStay(Collision collision)
    {
        ContactPoint c = collision.GetContact(0);
        dbgContact = $"{c.thisCollider.name}→{c.otherCollider.transform.root.name}/{c.otherCollider.name}";
    }

    void Awake()
    {
        body = HingeDrive.GetOrAdd<Rigidbody>(gameObject);
    }

    // 重さと重心の設定(TrackedLocomotion の Awake)が済んでから、つなぐ
    void Start()
    {
        Rigidbody parentBody = transform.parent != null ? transform.parent.GetComponentInParent<Rigidbody>() : null;
        if (parentBody == null)
        {
            Debug.LogError($"{name}: 接続先(砲塔の Rigidbody)がありません", this);
            enabled = false;
            return;
        }
        mount = parentBody;
        joint = HingeDrive.Connect(body, mount, Vector3.right, Vector3.up);

        // 角度の制限は、開始時の砲身が水平(ローカル角0)であることが前提
        joint.angularXMotion = ConfigurableJointMotion.Limited;
        SoftJointLimit low = joint.lowAngularXLimit;
        SoftJointLimit high = joint.highAngularXLimit;
        low.limit = invertLimits ? -maxElevation : -maxDepression;
        high.limit = invertLimits ? maxDepression : maxElevation;
        joint.lowAngularXLimit = low;
        joint.highAngularXLimit = high;

        ActorController actor = GetComponentInParent<ActorController>();
        VehicleData data = actor != null ? actor.vehicleData : null;
        speed = data != null ? data.gunElevationSpeed : 0f;
        body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, speed * Mathf.Deg2Rad * 2f);
        targetPitch = CurrentPitch();
        if (data != null) drive = data.gunDrive;
        Brake();

        if (speed <= 0f || !drive.IsValid)
        {
            string dataName = data != null ? data.name : "VehicleData なし";
            Debug.LogError($"{name}: {dataName} の速度か gunDrive が未設定、または不正です", this);
            enabled = false;    // 抵抗で保つだけにする
            return;
        }

        SetAimPosition(transform.position + transform.forward * 1000f);    // 初期目標の設定
    }

    void OnDisable()
    {
        if (joint != null) Brake();    // 駆動をやめても、受動的な抵抗は残る
    }

    // 取り付け先に対する、今の回転速度(度/秒)
    private float ActualSpeed()
    {
        return Vector3.Dot(body.angularVelocity - mount.angularVelocity, mount.rotation * Vector3.right) * Mathf.Rad2Deg;
    }

    // 駆動せず、抵抗だけで保つ
    private void Brake()
    {
        commandSpeed = 0f;
        HingeDrive.Resist(joint, drive, ActualSpeed(), ref slipping);
    }

    void FixedUpdate()
    {
        if (joint == null) return;

        dbgMode = mode.ToString();
        dbgCurrent = CurrentPitch();
        dbgCommand = commandSpeed;
        dbgActual = ActualSpeed();

        dbgContactLast = dbgContact;
        dbgContact = "";

        // 指示がないときは、押されて動いても戻さない(ギアとブレーキの抵抗だけ)
        if (mode == Mode.Hold)
        {
            Brake();
            return;
        }

        float current = CurrentPitch();
        float goal = mode == Mode.Aim ? PitchTo(aimPosition) : targetPitch;
        goal = Mathf.Clamp(goal, -maxElevation, maxDepression);
        float error = goal - current;

        dbgGoal = goal;

        // 目標の手前で止まれる速度にする
        float wanted = Mathf.Sign(error) * Mathf.Min(Mathf.Sqrt(2f * acceleration * Mathf.Abs(error)),
                                                    Mathf.Abs(error) / Time.fixedDeltaTime);

        // ワールドの点を狙うときは、砲塔(車体)が前後に傾く分を打ち消す
        if (mode == Mode.Aim)
        {
            wanted -= Vector3.Dot(mount.angularVelocity, mount.transform.right) * Mathf.Rad2Deg;
        }

        // 目標に着いたら、駆動をやめて抵抗で保つ
        if (Mathf.Abs(error) < 0.01f && Mathf.Abs(wanted) < 0.5f)
        {
            if (mode == Mode.Manual) mode = Mode.Hold;
            Brake();
            return;
        }

        wanted = Mathf.Clamp(wanted, -speed, speed);
        commandSpeed = Mathf.MoveTowards(commandSpeed, wanted, acceleration * Time.fixedDeltaTime);

        body.WakeUp();
        // 外力で指示より速く回されるときは、ギアの抵抗も加わる
        float actual = ActualSpeed();
        bool overrun = actual * commandSpeed > 0f && Mathf.Abs(actual) > Mathf.Abs(commandSpeed) + 1f;
        float torque = overrun ? drive.driveTorque + drive.kineticFriction : drive.driveTorque;
        HingeDrive.Drive(joint, invertMotor ? -commandSpeed : commandSpeed, torque);
    }

    // 手動で動かす。input はマウスの移動量(正で上向き)
    public void RotateManually(float input)
    {
        if (joint == null) return;

        if (input == 0f)
        {
            if (mode == Mode.Aim) mode = Mode.Hold;
            return;
        }

        float current = CurrentPitch();
        if (mode != Mode.Manual)
        {
            targetPitch = current;
            mode = Mode.Manual;
        }

        float next = targetPitch - input * manualSensitivity;
        next = Mathf.Clamp(next, current - manualMaxLead, current + manualMaxLead);
        targetPitch = Mathf.Clamp(next, -maxElevation, maxDepression);
    }

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        mode = Mode.Aim;
    }

    // 現在の角度
    public Quaternion GetBarrelRotation()
    {
        return transform.rotation;
    }

    // 目標の方向が、仰角・俯角の範囲に入っているか（砲塔のローカルで判定）
    // localAngle: 負=上向き(仰角)、正=下向き(俯角)
    public bool IsDirectionWithinLimits(Vector3 worldDirection, float margin, out float localAngle)
    {
        Vector3 local = transform.parent.InverseTransformDirection(worldDirection.normalized);
        localAngle = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
        return localAngle >= -(maxElevation - margin) && localAngle <= (maxDepression - margin);
    }

    // 砲塔から見た、今の砲身の角度
    private float CurrentPitch()
    {
        Vector3 local = transform.parent.InverseTransformDirection(body.rotation * Vector3.forward);
        return Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
    }

    private float PitchTo(Vector3 position)
    {
        Vector3 local = transform.parent.InverseTransformDirection(position - transform.position);
        return Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
    }
}
