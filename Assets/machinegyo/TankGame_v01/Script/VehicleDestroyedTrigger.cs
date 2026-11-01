using UnityEngine;
using UnityEngine.Events;

// 指定した vehicleId の車両が撃破されたら、onTriggered を呼ぶ
public class VehicleDestroyedTrigger : MonoBehaviour
{
    public string vehicleId;
    public bool triggerOnce = true;
    public UnityEvent onTriggered;

    private bool hasTriggered = false;

    void OnEnable() { VehicleIdentity.Destroyed += OnDestroyed; }
    void OnDisable() { VehicleIdentity.Destroyed -= OnDestroyed; }

    private void OnDestroyed(VehicleIdentity victim)
    {
        if (triggerOnce && hasTriggered) return;
        if (string.IsNullOrEmpty(vehicleId) || victim.vehicleId != vehicleId) return;

        hasTriggered = true;
        onTriggered?.Invoke();
    }
}
