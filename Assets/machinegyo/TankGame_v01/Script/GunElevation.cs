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

    [Header("反動(後退部のモデルを指定する。空なら見た目は動かず、反力だけ加わる)")]
    public Transform recoilPart;

    [Header("物理駆動")]
    public float acceleration = 180f;       // 俯仰の加速・減速(度/秒^2)
    public float manualSensitivity = 0.02f; // 手動操作: マウス移動量1あたりの角度(度)
    public float manualMaxLead = 10f;       // 手動操作: 目標角が今の向きより先行できる上限(度)
    public bool invertLimits = false;       // 仰角と俯角の制限が逆になる場合はオン

    [Header("確認用(読み取り専用)")]
    public string dbgMode;
    public float dbgCurrent;    // 今の角度(度)
    public float dbgGoal;       // 目標の角度(度)
    public float dbgCommand;    // 基準角が動いている速度(度/秒)
    public float dbgSetpoint;   // 基準角(度)。実際の角度との差が、拘束で支えているずれ
    public bool dbgSlipped;     // 直前のステップで、安全弁が働いて滑ったか
    public float dbgRecoil;     // 今の後退量(m)
    public float dbgActual;     // 実際の速度(度/秒)

    private enum Mode { Hold, Aim, Manual }
    private Mode mode = Mode.Hold;
    private Vector3 aimPosition;
    private float targetPitch;     // 砲塔から見た目標角(度)。負=上向き、正=下向き
    private float speed;           // 最高速度(度/秒)。VehicleData から読む
    private MountDriveData drive = new MountDriveData();    // VehicleData から読む
    private AngleServo servo;      // 角度を常に拘束する制御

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
        servo = new AngleServo(joint, drive, false, -maxElevation, maxDepression, targetPitch);

        if (speed <= 0f || !drive.IsValid)
        {
            string dataName = data != null ? data.name : "VehicleData なし";
            Debug.LogError($"{name}: {dataName} の速度か gunDrive が未設定、または不正です", this);
            servo.Release();
            enabled = false;
            return;
        }

        SetAimPosition(transform.position + transform.forward * 1000f);    // 初期目標の設定
    }

    void OnDisable()
    {
        if (servo != null) servo.Release();    // 制御をやめても、安全弁のトルクで抵抗する
    }

    // 取り付け先に対する、今の回転速度(度/秒)
    private float ActualSpeed()
    {
        return Vector3.Dot(body.angularVelocity - mount.angularVelocity, mount.rotation * Vector3.right) * Mathf.Rad2Deg;
    }

    void FixedUpdate()
    {
        if (servo == null) return;

        float current = CurrentPitch();
        float goal = current;
        float bias = 0f;    // ワールドの点を狙うときは、砲塔(車体)が前後に傾く分を打ち消す
        if (mode == Mode.Aim)
        {
            goal = Mathf.Clamp(PitchTo(aimPosition), -maxElevation, maxDepression);
            bias = -Vector3.Dot(mount.angularVelocity, mount.rotation * Vector3.right) * Mathf.Rad2Deg;
        }
        else if (mode == Mode.Manual)
        {
            goal = targetPitch;
        }

        if (mode != Mode.Hold) body.WakeUp();
        servo.Step(current, mode != Mode.Hold, goal, speed, acceleration, bias);
        StepRecoil();

        dbgMode = mode.ToString();
        dbgCurrent = current;
        dbgGoal = goal;
        dbgCommand = servo.SetpointSpeed;
        dbgSetpoint = servo.Setpoint;
        dbgSlipped = servo.Slipped;
        dbgActual = ActualSpeed();

        dbgContactLast = dbgContact;
        dbgContact = "";
    }

    // 手動で動かす。input はマウスの移動量(正で上向き)
    public void RotateManually(float input)
    {
        if (joint == null) return;

        if (input == 0f)
        {
            if (mode == Mode.Aim) mode = Mode.Hold;    // 基準角は、今の位置で止まる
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

    // ---- 反動・駐退 ----
    // 後退する部分を、質量・バネ・ダンパーの1次元の動きとして計算する(物理のジョイントは増やさない)。
    // 反力は、俯仰軸の位置に、砲の軸の向きで加える。軸が俯仰軸を通るので、砲を上下に回すトルクは出ない。
    // 臨界減衰にして、後退量の最大がちょうど recoilStroke になるように、バネとダンパーを撃つたびに決める:
    //   x(t) = v0・t・e^(-ωt) の最大値は v0 / (ω・e) なので、ω = v0 / (e・stroke)。バネ k = m・ω^2、ダンパー c = 2・m・ω

    private float recoilMass, recoilStroke;      // WeaponData から設定される
    private float recoilK, recoilC;              // 今の反動のバネ(N/m)とダンパー(N・s/m)
    private float recoilX, recoilV;              // 後退量(m、後ろが正)と、その速度(m/s)
    private bool recoilActive;
    private Vector3 recoilHome;                  // 後退部の、元のローカル位置

    public void SetupRecoil(float mass, float stroke)
    {
        recoilMass = mass;
        recoilStroke = stroke;
        if (recoilPart != null) recoilHome = recoilPart.localPosition;
    }

    // 発射のとき、反動の運動量(N・s)を与える
    public void Recoil(float momentum)
    {
        if (recoilMass <= 0f || recoilStroke <= 0f || momentum <= 0f) return;

        float v0 = recoilV + momentum / recoilMass;    // 後退が残っているときは、足す
        float omega = v0 / (Mathf.Exp(1f) * recoilStroke);
        recoilK = recoilMass * omega * omega;
        recoilC = 2f * recoilMass * omega;
        recoilV = v0;
        recoilActive = true;
    }

    private void StepRecoil()
    {
        if (!recoilActive) return;

        float dt = Time.fixedDeltaTime;
        recoilV += (-recoilK * recoilX - recoilC * recoilV) / recoilMass * dt;
        recoilX += recoilV * dt;
        if (recoilX < 0f)
        {
            recoilX = 0f;
            recoilV = Mathf.Max(recoilV, 0f);
        }

        // バネとダンパーが後退部を前へ押す力の反作用が、砲の本体(砲塔側)を後ろへ押す
        float force = recoilK * recoilX + recoilC * recoilV;
        body.AddForceAtPosition(-transform.forward * force, body.position);
        dbgRecoil = recoilX;

        if (recoilX < 0.0005f && Mathf.Abs(recoilV) < 0.01f)
        {
            recoilActive = false;
            recoilX = 0f;
            recoilV = 0f;
            dbgRecoil = 0f;
        }
    }

    // 見た目は、物理の1ステップ先まで見越して、なめらかに動かす
    void Update()
    {
        if (recoilPart == null || recoilMass <= 0f) return;

        float x = recoilActive ? Mathf.Max(0f, recoilX + recoilV * (Time.time - Time.fixedTime)) : 0f;
        Vector3 axis = recoilPart.parent != null ? recoilPart.parent.InverseTransformDirection(transform.forward) : transform.forward;
        recoilPart.localPosition = recoilHome - axis * x;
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
