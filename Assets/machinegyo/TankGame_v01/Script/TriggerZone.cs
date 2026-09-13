using UnityEngine;
using UnityEngine.Events;

public class TriggerZone : MonoBehaviour
{
    public enum ActorFilter { Player, Enemy, Any }

    [Header("反応する対象")]
    public ActorFilter actorFilter = ActorFilter.Player;

    [Header("一度だけ発動するか")]
    public bool triggerOnce = true;
    private bool hasTriggered = false;

    [Header("発動時に呼ぶ処理（Inspectorで自由に割り当て）")]
    public UnityEvent onTriggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;

        GameObject rootObject = other.transform.root.gameObject;    // root（一番上の親）のタグを取得して判定する

        bool matches = actorFilter switch
        {
            ActorFilter.Player => rootObject.CompareTag("Player"),
            ActorFilter.Enemy => rootObject.CompareTag("Enemy"),
            ActorFilter.Any => rootObject.CompareTag("Player") || rootObject.CompareTag("Enemy"),
            _ => false
        };
        
        if (!matches) return;
        
        hasTriggered = true;
        //Debug.Log($"[判定チェック] フィルター: {actorFilter} | 触れたタグ: {rootObject.tag} | 一致したか: {matches}");
        onTriggered?.Invoke();
    }
}
