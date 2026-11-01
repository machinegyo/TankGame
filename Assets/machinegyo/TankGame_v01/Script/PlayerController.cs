using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public static PlayerController Current { get; private set; }

    public UnityEngine.InputSystem.PlayerInput playerInput;
    public TankController possessed;    // 今、操作している車両

    private InputAction move, fire, brake;
    private float searchTimer = 0f;

    void Awake()
    {
        Current = this;
        if (playerInput == null) playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void OnEnable()
    {
        playerInput.actions.FindActionMap("Player").Enable();
        move = playerInput.actions["Move"];
        fire = playerInput.actions["Fire"];
        brake = playerInput.actions["Brake"];
    }

    void OnDisable()
    {
        playerInput.actions.FindActionMap("Player").Disable();
    }

    void Update()
    {
        if (possessed == null || possessed.Control != TankController.ControlMode.Player)
        {
            possessed = null;
            searchTimer -= Time.unscaledDeltaTime;
            if (searchTimer <= 0f)
            {
                searchTimer = 0.5f;
                FindPlayerTank();
            }
            return;
        }

        possessed.SetPlayerInput(move.ReadValue<Vector2>(), fire.IsPressed(), brake.IsPressed());

        // 【仮】動作確認用。Tabで、同じチームの次の車両へ乗り換える
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            PossessNextAlly();
        }
    }

    private void FindPlayerTank()
    {
        foreach (TankController t in FindObjectsByType<TankController>(FindObjectsSortMode.None))
        {
            if (t.Control == TankController.ControlMode.Player)
            {
                possessed = t;
                return;
            }
        }
    }

    // 操作する車両を切り替える
    public void Possess(TankController next)
    {
        if (next == null || next == possessed) return;
        if (TpsCamera.tpsCamera != null && TpsCamera.tpsCamera.isScoping) return;    // スコープ中は切り替えない

        if (possessed != null) possessed.SetControl(TankController.ControlMode.AI);
        next.SetControl(TankController.ControlMode.Player);
        possessed = next;

        if (TpsCamera.tpsCamera != null)
        {
            TpsCamera.tpsCamera.SetFollowTarget(next.transform, next.scopeAnchor);
        }
    }

    private void PossessNextAlly()
    {
        VehicleIdentity me = possessed.GetComponent<VehicleIdentity>();
        if (me == null) return;

        var allies = new List<TankController>();
        foreach (VehicleIdentity v in VehicleIdentity.All)
        {
            if (v == null || v.teamId != me.teamId) continue;
            TankController t = v.GetComponent<TankController>();
            if (t != null) allies.Add(t);
        }
        if (allies.Count < 2) return;

        int i = allies.IndexOf(possessed);
        Possess(allies[(i + 1) % allies.Count]);
    }
}
