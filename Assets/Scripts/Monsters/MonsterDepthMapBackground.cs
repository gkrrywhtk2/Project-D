using UnityEngine;

namespace ProjectD.Monsters
{
    /// <summary>
    /// Makes room for monster depth orders while retaining the map's authored
    /// background and foreground ordering. Runs before map streaming starts.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class MonsterDepthMapBackground : MonoBehaviour
    {
        [Tooltip("Only Default-layer map sprites at or below this order are backgrounds.")]
        [SerializeField] private int highestBackgroundOrder = -9;

        private void Awake()
        {
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer item = renderers[i];
                if (item.sortingLayerID == 0 && item.sortingOrder <= highestBackgroundOrder)
                    item.sortingOrder = Mathf.Max(short.MinValue, item.sortingOrder - MonsterDepthOrdering.BackgroundOffset);
            }
        }
    }
}
