using UnityEngine;
using UnityEngine.Events;

public class TriggerZone : MonoBehaviour
{
    public enum ActorFilter { Player, Enemy, Any }

    [Header("反応する対象")]
    public bool anyTeam = false;    // ONなら、どのチームの車両でも反応する
    public int teamId = 0;          // anyTeam がOFFのとき、このチームの車両だけ反応する

    [Header("一度だけ発動するか")]
    public bool triggerOnce = true;
    private bool hasTriggered = false;

    [Header("発動時に呼ぶ処理（Inspectorで自由に割り当て）")]
    public UnityEvent onTriggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;

        VehicleIdentity v = other.GetComponentInParent<VehicleIdentity>();
        if (v == null) return;
        if (!anyTeam && v.teamId != teamId) return;

        hasTriggered = true;
        onTriggered?.Invoke();
    }
}
