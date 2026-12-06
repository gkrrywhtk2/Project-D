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

        public void Spawn()
        {
            if (monsterData == null || monsterData.Prefab == null || sceneCamera == null || battleArea == null)
            {
                Debug.LogWarning("A monster data asset, its prefab, a camera, and a battle area are required to spawn a test monster.", this);
                return;
            }

            MonsterUnit prefab = monsterData.Prefab;
            MonsterUnit monster = Instantiate(prefab, new Vector3(0f, 0f, spawnZ), prefab.transform.rotation);
            if (!monster.Initialize(monsterData))
            {
                Debug.LogWarning("Could not initialize the monster with the selected data.", monster);
                Destroy(monster.gameObject);
                return;
            }
            monster.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, scaleMultiplier);
            BoxCollider2D hitbox = monster.Hitbox != null ? monster.Hitbox.Collider : null;
            if (hitbox == null || !hitbox.isActiveAndEnabled)
            {
                Debug.LogWarning("The monster prefab needs an enabled HITBOX with a BoxCollider2D.", monster);
                Destroy(monster.gameObject);
                return;
            }

            Physics2D.SyncTransforms();
            Bounds bounds = hitbox.bounds;
            float minY = battleArea.BottomY - (bounds.min.y - monster.transform.position.y);
            float maxY = battleArea.TopY - (bounds.max.y - monster.transform.position.y);
            if (maxY < minY)
            {
                Debug.LogWarning("The monster HITBOX does not fit inside the battle area's height.", monster);
                Destroy(monster.gameObject);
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
                Destroy(monster.gameObject);
                return;
            }

            Vector3 spawnPosition = rightEdgeRay.GetPoint(distance);
            spawnPosition.x += Mathf.Max(0f, rightEdgeMargin);
            spawnPosition.y = spawnY;
            spawnPosition.z = spawnZ;
            monster.transform.position = spawnPosition;
        }
    }
}
