using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SpawnManager : MonoBehaviour
{
    public GameObject enemyPrefab;  // 敵のプレハブ
    public List<Transform> spawnPoints;  // スポーンポイントのリスト
    public int maxEnemies = 128;  // 最大湧き数
    public int currentMaxEnemies = 16;   // 現在の最大湧き数
    private int currentEnemies = 0;  // 現在の敵数
    public float spawnInterval = 1.0f;  // スポーン間隔
    public float minDistance = 10.0f;  // 周辺に敵がいる場合でも湧くことが可能な距離

    public int maxTotalSpawns = 5;      // 生成上限数（0以下で無制限のまま）
    private int totalSpawnedSoFar = 0;  // スポーン済みの数
    public bool startOnAwake = true;    // falseならTriggerZone等からActivate()を呼ぶまで待機

    private void Start()
    {
        // 敵の総数を取得する
        UpdateEnemyCount();

        if (startOnAwake)
        {
            // スポーンを開始
            StartCoroutine(SpawnEnemies());
        }
    }

    // TriggerZoneのonTriggeredから呼べる公開メソッド
    public void Activate()
    {
        StartCoroutine(SpawnEnemies());
    }

    // 敵の総数を取得する
    private void UpdateEnemyCount()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        currentEnemies = enemies.Length;
    }

    private IEnumerator SpawnEnemies()
    {
        while (maxTotalSpawns <= 0 || totalSpawnedSoFar < maxTotalSpawns)
        {
            yield return new WaitForSeconds(spawnInterval);
            yield return null; // 1フレーム待機

            UpdateEnemyCount(); // コルーチン内で参照する前にcurrentEnemiesの値を取得！

            if (currentEnemies < currentMaxEnemies)
            {
                // スポーンポイントをランダムに選択
                Transform spawnPoint = GetRandomSpawnPoint();

                // スポーンポイントの周囲に他の敵がいないか確認
                if (!IsOtherEnemyNearby(spawnPoint.position))
                {
                    // 敵の生成
                    //GameObject enemy = Instantiate(enemyPrefab, spawnPoint.position, spawnPoint.rotation);

                    //スポーンポイントに最も近いNavMesh上の座標に敵を生成
                    NavMeshHit navHit;
                    if (NavMesh.SamplePosition(spawnPoint.position, out navHit, 50.0f, NavMesh.AllAreas))
                    {
                        GameObject enemy = Instantiate(enemyPrefab, navHit.position, spawnPoint.rotation);

                        // 生成した敵に、自分自身(SpawnManager)への参照を渡す
                        TankController tank = enemy.GetComponent<TankController>();
                        if (tank != null)
                        {
                            tank.spawnManager = this;
                        }

                        totalSpawnedSoFar++;
                        UpdateEnemyCount();
                    }
                    UpdateEnemyCount(); // 敵追加時に総数を再カウント
                    //Debug.Log("!!!Spawn!!!" + currentEnemies);
                    
                }
            }
        }
    }

    //public void EnemyDestroyed()
    //{
    //    // 敵撃破時に総数を再カウント
    //    UpdateEnemyCount();
    //    currentEnemies--;
    //    Debug.Log("currentEnemies: " + currentEnemies);

    //    if (currentEnemies <= 0)
    //    {
    //        GameManager.instance.Victory();
    //    }
    //}

    // スポーンポイントをランダムに選択
    private Transform GetRandomSpawnPoint()
    {
        // ランダムなインデックスを選択
        int randomIndex = Random.Range(0, spawnPoints.Count);

        // 選択したインデックスのスポーンポイントを返す
        return spawnPoints[randomIndex];
    }

    // スポーンポイントの周囲に他の敵がいないか確認
    private bool IsOtherEnemyNearby(Vector3 spawnPosition)
    {
        // すべての敵の位置を取得
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");

        foreach (GameObject enemy in enemies)
        {
            // スポーンポイントと他の敵の距離を計算
            float distance = Vector3.Distance(spawnPosition, enemy.transform.position);

            // 一定範囲内に他の敵がいる場合はtrueを返す
            if (distance < minDistance)
            {
                return true;
            }
        }

        return false;
    }
}
