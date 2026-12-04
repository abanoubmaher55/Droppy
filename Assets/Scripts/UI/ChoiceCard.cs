using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // One answer card on the question screen: holds the data, the root rect,
    // the button and the glow effect. Built in GameplayController.BuildChoiceCard().
    public class ChoiceCard
    {
        public FixChoice choice;
        public RectTransform root;
        public Button button;
        public ChoiceCardFX fx;
    }
}
