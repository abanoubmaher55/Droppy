using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Transparent tab buttons over a background image sometimes stop catching
    // touches when their Image alpha is 0 with "Raycast Target" quirks, or when
    // an invisible graphic sits on top. Add this to the Canvas: it makes sure
    // every Button has a raycastable graphic and no invisible image blocks it.
    public class TransparentButtonFix : MonoBehaviour
    {
        void Start() { Fix(); }

        public void Fix()
        {
            var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var b in buttons)
            {
                if (b == null) continue;

                // A GameObject can only hold one Graphic, so never try to add an Image
                // next to a RawImage. Take whatever graphic the button already has.
                Graphic g = b.targetGraphic;
                if (g == null) g = b.GetComponent<Graphic>();
                if (g == null && b.GetComponent<Image>() == null && b.GetComponent<RawImage>() == null)
                {
                    g = b.gameObject.AddComponent<Image>();
                    if (g != null) g.color = new Color(1, 1, 1, 0f); // invisible but raycastable
                }
                if (g != null) g.raycastTarget = true;
            }
        }
    }
}
