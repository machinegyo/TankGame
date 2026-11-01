using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public UnityEngine.InputSystem.PlayerInput playerInput;
    public TankController possessed;    // 今、操作している車両

    private InputAction move, fire, brake;
    private float searchTimer = 0f;

    void Awake()
    {
        if (playerInput == null) playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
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
}
