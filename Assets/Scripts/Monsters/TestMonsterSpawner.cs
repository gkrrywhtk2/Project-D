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
            Vector3 scale = prefab.transform.localScale * Mathf.Max(0.01f, scaleMultiplier);
            Quaternion rotation = prefab.transform.rotation;
            BoxCollider2D hitbox = prefab.Hitbox != null ? prefab.Hitbox.Collider : null;
            if (hitbox == null)
            {
                Debug.LogWarning("The monster prefab needs a HITBOX with a BoxCollider2D.", prefab);
                return;
            }

            // Calculate the SO-configured hitbox at the intended scale before activating a pooled monster.
            Matrix4x4 hitboxToRoot = prefab.transform.worldToLocalMatrix * hitbox.transform.localToWorldMatrix;
            Matrix4x4 hitboxToWorld = Matrix4x4.TRS(Vector3.zero, rotation, scale) * hitboxToRoot;
            Vector2 size = monsterData.HitboxSize;
            Vector3 center = hitboxToWorld.MultiplyPoint3x4(monsterData.HitboxOffset);
            Vector3 xAxis = hitboxToWorld.MultiplyVector(new Vector3(size.x * 0.5f, 0f, 0f));
            Vector3 yAxis = hitboxToWorld.MultiplyVector(new Vector3(0f, size.y * 0.5f, 0f));
            float halfWidth = Mathf.Abs(xAxis.x) + Mathf.Abs(yAxis.x);
            float halfHeight = Mathf.Abs(xAxis.y) + Mathf.Abs(yAxis.y);
            float minY = battleArea.BottomY - center.y + halfHeight;
            float maxY = battleArea.TopY - center.y - halfHeight;
            if (maxY < minY)
            {
                Debug.LogWarning("The monster HITBOX does not fit inside the battle area's height.", this);
                return;
            }

            float spawnY = Random.Range(minY, maxY);
            Plane playPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, spawnZ));
            Ray lowerRay = sceneCamera.ViewportPointToRay(new Vector3(1f, 0f, 0f));
            Ray upperRay = sceneCamera.ViewportPointToRay(new Vector3(1f, 1f, 0f));
            if (!playPlane.Raycast(lowerRay, out float lowerDistance) ||
                !playPlane.Raycast(upperRay, out float upperDistance))
            {
                Debug.LogWarning("Could not find the camera's right edge on the monster play plane.", this);
                return;
            }
            Vector3 lower = lowerRay.GetPoint(lowerDistance);
            Vector3 upper = upperRay.GetPoint(upperDistance);
            float edgeHeight = upper.y - lower.y;
            if (Mathf.Abs(edgeHeight) < 0.0001f)
            {
                Debug.LogWarning("The camera's right edge cannot be projected onto the monster play plane.", this);
                return;
            }

            float hitboxBottom = spawnY + center.y - halfHeight;
            float hitboxTop = spawnY + center.y + halfHeight;
            float edgeAtBottom = Mathf.LerpUnclamped(lower.x, upper.x, (hitboxBottom - lower.y) / edgeHeight);
            float edgeAtTop = Mathf.LerpUnclamped(lower.x, upper.x, (hitboxTop - lower.y) / edgeHeight);
            float spawnX = Mathf.Max(edgeAtBottom, edgeAtTop) + Mathf.Max(0f, rightEdgeMargin) - center.x + halfWidth;
            Vector3 spawnPosition = new Vector3(spawnX, spawnY, spawnZ);
            if (!MonsterPool.Instance.TryRent(monsterData, spawnPosition, rotation, scale, out _))
                Debug.LogWarning("Could not obtain a monster with the selected data.", this);
        }
    }
}
