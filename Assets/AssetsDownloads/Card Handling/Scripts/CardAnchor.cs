using UnityEngine;

namespace CardHandling
{
    //anchor component for cards in hand, these are sorted horizontally and cards lerp towards them
    public class CardAnchor : MonoBehaviour
    {
        private RectTransform rt;

        public RectTransform RT
        {
            get
            {
                if (rt == null)
                {
                    rt = GetComponent<RectTransform>();
                }

                return rt;
            }
        }

        private void Start()
        {
            rt = GetComponent<RectTransform>();
        }
    }
}