using UnityEngine;

namespace ProjectD.Monsters
{
    /// <summary>Reserves a high-resolution order range between the map and game UI.</summary>
    internal static class MonsterDepthOrdering
    {
        // On the current map all background sprites have an order of -9 or lower.
        // Moving those orders down by this amount leaves the range below available
        // while preserving their original ordering relative to one another.
        public const int BackgroundOffset = 30000;
        public const int Minimum = -30000;
        public const int Maximum = 0;
        private const float Center = -15000f;
        private const float OrdersPerWorldUnit = 1000f;

        public static int FromBottomY(float bottomY) =>
            Mathf.Clamp(Mathf.RoundToInt(Center - bottomY * OrdersPerWorldUnit), Minimum, Maximum);
    }
}
