using UnityEngine;
using UnityEngine.UI;

namespace IdleRPG.UI
{
    /// <summary>
    /// One pass that gives every button under a canvas the shared press behaviour.
    ///
    /// ELI5: walk the screen once and every button you can SEE gets the same press feel. The invisible catchers
    /// (tap-anywhere-to-close areas) are skipped because there is nothing to animate, the bottom tabs keep their
    /// own lift, and a button can opt out with <see cref="UiPressSkip"/>.
    /// </summary>
    public static class UiPressStandard
    {
        /// <summary>Applies the behaviour to every eligible button under <paramref name="root"/>.</summary>
        public static int Apply(GameObject root)
        {
            if (root == null)
            {
                return 0;
            }

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            int decorated = 0;

            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];

                if (button == null)
                {
                    continue;
                }

                if (button.GetComponent<UiPlateButton>() != null)
                {
                    continue;   // already carries the standard
                }

                if (button.GetComponent<FantasyTabButton>() != null)
                {
                    continue;   // the bottom tabs have their own lift and halo
                }

                if (button.GetComponent<UiPressSkip>() != null)
                {
                    continue;
                }

                if (!HasVisibleFace(button))
                {
                    continue;
                }

                if (UiPlateButton.Ensure(button) != null)
                {
                    decorated++;
                }
            }

            return decorated;
        }

        /// <summary>False for the invisible tap catchers and scrims that only close things.</summary>
        private static bool HasVisibleFace(Button button)
        {
            Graphic target = button.targetGraphic;

            if (target == null)
            {
                return false;
            }

            if (target is Image image && image.sprite == null && image.color.a <= 0.05f)
            {
                return false;
            }

            return true;
        }
    }
}