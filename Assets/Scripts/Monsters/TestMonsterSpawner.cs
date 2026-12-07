using ProjectD.DicePlacement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectD.Monsters
{
    [RequireComponent(typeof(Button))]
    public sealed class TestMonsterSpawner : MonoBehaviour
    {
        [SerializeField] private MonsterData monsterData;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private BattleArea battleArea;
        [SerializeField] private float spawnZ;
        [SerializeField, Min(0f)] private float rightEdgeMargin = 1f;
        [SerializeField, Min(0.01f)] private float scaleMultiplier = 0.7f;

        private void Start()
        {
            if (monsterData != null)
                MonsterPool.Instance.Prewarm(monsterData);
        }

        public void Spawn()
        {
            if (monsterData == null || monsterData.Prefab == null || sceneCamera == null || battleArea == null)
            {
                Debug.LogWarning("A monster data asset, its prefab, a camera, and a battle area are required to spawn a test monster.", this);
                return;
            }

            MonsterUnit prefab = monsterData.Prefab;
            MonsterPool pool = MonsterPool.Instance;
            Vector3 scale = prefab.transform.localScale * Mathf.Max(0.01f, scaleMultiplier);
            if (!pool.TryRent(monsterData, new Vector3(0f, 0f, spawnZ), prefab.transform.rotation, scale,
                out MonsterUnit monster))
            {
                Debug.LogWarning("Could not obtain a monster with the selected data.", this);
                return;
            }
            BoxCollider2D hitbox = monster.Hitbox != null ? monster.Hitbox.Collider : null;
            if (hitbox == null || !hitbox.isActiveAndEnabled)
            {
                Debug.LogWarning("The monster prefab needs an enabled HITBOX with a BoxCollider2D.", monster);
                pool.Return(monster);
                return;
            }

            Physics2D.SyncTransforms();
            Bounds bounds = hitbox.bounds;
            float minY = battleArea.BottomY - (bounds.min.y - monster.transform.position.y);
            float maxY = battleArea.TopY - (bounds.max.y - monster.transform.position.y);
            if (maxY < minY)
            {
                Debug.LogWarning("The monster HITBOX does not fit inside the battle area's height.", monster);
                pool.Return(monster);
                return;
            }

            float spawnY = Random.Range(minY, maxY);
            Vector3 lanePosition = new Vector3(sceneCamera.transform.position.x, spawnY, spawnZ);
            float viewportY = sceneCamera.WorldToViewportPoint(lanePosition).y;
            Ray rightEdgeRay = sceneCamera.ViewportPointToRay(new Vector3(1f, viewportY, 0f));
            Plane playPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, spawnZ));
            if (!playPlane.Raycast(rightEdgeRay, out float distance))
            {
                Debug.LogWarning("Could not find the camera's right edge on the monster play plane.", this);
                pool.Return(monster);
                return;
            }

            Vector3 spawnPosition = rightEdgeRay.GetPoint(distance);
            spawnPosition.x += Mathf.Max(0f, rightEdgeMargin);
            spawnPosition.y = spawnY;
            spawnPosition.z = spawnZ;
            monster.transform.position = spawnPosition;
            MonsterUnit.InvalidateDefenseSync();
        }
    }
}
