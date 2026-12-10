using UnityEngine;

// 左右に旋回する機構。誰が操作しているかは知らず、指示されたとおりに動く
// 砲塔は車体とは別の Rigidbody にして、ジョイントの駆動で回す(Transform は直接書き換えない)
public class TurretTraverse : MonoBehaviour
{

    // 照準点を調べるときの設定(操作側が読む。Inspectorの設定値を保つため、ここに置いている)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    [Header("物理駆動")]
    public float acceleration = 120f;       // 旋回の加速・減速(度/秒^2)
    public float manualSensitivity = 0.02f; // 手動操作: マウス移動量1あたりの角度(度)
    public float manualMaxLead = 30f;       // 手動操作: 目標角が今の向きより先行できる上限(度)
    public bool invertMotor = false;        // 目標と逆に回る場合はオン

    [Header("確認用(読み取り専用)")]
    public string dbgMode;
    public float dbgCurrent;    // 今の角度(度)
    public float dbgGoal;       // 目標の角度(度)
    public float dbgCommand;    // 指示している速度(度/秒)
    public float dbgActual;     // 実際の速度(度/秒)

    public bool dbgLog = false;    // ONなら、1秒ごとに状態を Console に出す
    private float dbgNextLog;

    private enum Mode { Hold, Aim, Manual }
    private Mode mode = Mode.Hold;
    private Vector3 aimPosition;
    private float targetYaw;       // 車体から見た目標角(度)。Hold と Manual で使う
    private float speed;           // 最高速度(度/秒)。VehicleData から読む
    private MountDriveData drive = new MountDriveData();    // VehicleData から読む
    private bool slipping;         // 抵抗に負けて回っている最中か
    private float commandSpeed;    // モーターに指示している速度(度/秒)

    private Rigidbody body;
    private Rigidbody hull;
    private ConfigurableJoint joint;

    [System.NonSerialized] public string dbgContact = "";    // 直前の物理ステップで触れた相手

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
            Debug.LogError($"{name}: 接続先(車体の Rigidbody)がありません", this);
            enabled = false;
            return;
        }
        hull = parentBody;
        joint = HingeDrive.Connect(body, hull, Vector3.up, Vector3.forward);

        ActorController actor = GetComponentInParent<ActorController>();
        VehicleData data = actor != null ? actor.vehicleData : null;
        speed = data != null ? data.turretTraverseSpeed : 0f;
        body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, speed * Mathf.Deg2Rad * 2f);
        targetYaw = CurrentYaw();
        if (data != null) drive = data.turretDrive;
        Brake();

        if (speed <= 0f || !drive.IsValid)
        {
            string dataName = data != null ? data.name : "VehicleData なし";
            Debug.LogError($"{name}: {dataName} の速度か turretDrive が未設定、または不正です", this);
            enabled = false;    // 抵抗で保つだけにする
            return;
        }
    }

    void OnDisable()
    {
        if (joint != null) Brake();    // 駆動をやめても、受動的な抵抗は残る
    }

    // 取り付け先に対する、今の回転速度(度/秒)
    private float ActualSpeed()
    {

        return Vector3.Dot(body.angularVelocity - hull.angularVelocity, hull.rotation * Vector3.up) * Mathf.Rad2Deg;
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
        dbgCurrent = CurrentYaw();
        dbgCommand = commandSpeed;
        dbgActual = ActualSpeed();

        if (dbgLog && Time.time >= dbgNextLog)
        {
            dbgNextLog = Time.time + 1f;
            LogState();
        }

        dbgContact = "";    // 次の物理ステップの接触を、改めて記録する

        // 指示がないときは、押されて動いても戻さない(ギアとブレーキの抵抗だけ)
        if (mode == Mode.Hold)
        {
            Brake();
            return;
        }

        float current = CurrentYaw();
        float goal = mode == Mode.Aim ? YawTo(aimPosition) : targetYaw;
        float error = Mathf.DeltaAngle(current, goal);

        dbgGoal = goal;

        // 目標の手前で止まれる速度にする
        float wanted = Mathf.Sign(error) * Mathf.Min(Mathf.Sqrt(2f * acceleration * Mathf.Abs(error)),
                                                    Mathf.Abs(error) / Time.fixedDeltaTime);

        // ワールドの点を狙うときは、車体が旋回する分を打ち消す
        if (mode == Mode.Aim)
        {
            wanted -= Vector3.Dot(hull.angularVelocity, (hull.rotation * Vector3.up)) * Mathf.Rad2Deg;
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

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        mode = Mode.Aim;
    }

    public void ClearAim()
    {
        if (mode == Mode.Hold || joint == null) return;
        mode = Mode.Hold;
    }

    // 手動で回す。input はマウスの移動量。目標角を動かすだけで、回すのはモーター
    public void RotateManually(float input)
    {
        if (joint == null) return;

        if (input == 0f)
        {
            if (mode == Mode.Aim) mode = Mode.Hold;
            return;
        }

        float current = CurrentYaw();
        if (mode != Mode.Manual)
        {
            targetYaw = current;
            mode = Mode.Manual;
        }

        float lead = Mathf.DeltaAngle(current, targetYaw + input * manualSensitivity);
        targetYaw = current + Mathf.Clamp(lead, -manualMaxLead, manualMaxLead);
    }

    // 車体から見た、今の砲塔の角度
    private float CurrentYaw()
    {
        Vector3 forward = Quaternion.Inverse(hull.rotation) * (body.rotation * Vector3.forward);
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }

    // 車体から見た、座標の方向(左右角度)
    private float YawTo(Vector3 position)
    {
        Vector3 local = Quaternion.Inverse(hull.rotation) * (position - body.position);
        return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
    }

    // 原因調べ用。角度はすべて、車体の正面を0とした左右角(度)
    private void LogState()
    {
        string aim = mode == Mode.Aim ? YawTo(aimPosition).ToString("F0") : "なし";

        // 見た目の砲身がある方向: 砲身の描画範囲の中心が、旋回軸から見てどちらにあるか(軸の向きに依存しない)
        string visible = "不明";
        GunElevation gun = GetComponentInChildren<GunElevation>();
        Renderer[] renderers = gun != null ? gun.GetComponentsInChildren<Renderer>() : new Renderer[0];
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            visible = YawTo(bounds.center).ToString("F0");
        }

        Vector3 zAxis = hull.transform.InverseTransformDirection(transform.forward);
        float transformYaw = Mathf.Atan2(zAxis.x, zAxis.z) * Mathf.Rad2Deg;

        Debug.Log($"[砲塔] {transform.root.name}/{name} mode={mode} invert={invertMotor} "
                  + $"目標={aim} 物理={CurrentYaw():F0} Transform={transformYaw:F0} 見た目の砲身={visible} "
                  + $"指示速度={commandSpeed:F0} 実速度={dbgActual:F0} 接続先={hull.name} 親={transform.parent.name} "
                  + $"駆動トルク={drive.driveTorque:F0} 砲塔の接触={dbgContact} "
                  + (gun != null ? $"砲身の接触={gun.dbgContactLast} 砲身の角度={gun.dbgCurrent:F0}/{gun.dbgGoal:F0}" : "砲身なし"), this);
    }
}
