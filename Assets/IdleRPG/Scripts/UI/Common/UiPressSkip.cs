using UnityEngine;

namespace IdleRPG.UI
{
    /// <summary>
    /// Marks a button that must stay plain. The only shipped case is the training-tree node: the page carries
    /// 1,357 of them, and the shared press component cost one Update each for a squeeze nobody needed.
    /// </summary>
    public sealed class UiPressSkip : MonoBehaviour
    {
    }
}