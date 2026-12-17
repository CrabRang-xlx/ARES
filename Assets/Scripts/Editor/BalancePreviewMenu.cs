using EpochOfWar.Core;
using UnityEditor;

namespace EpochOfWar.Editor
{
    internal static class BalancePreviewMenu
    {
        private const string MenuPath = "Epoch of War/Balance/100 HP Preview";

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            SessionState.SetBool(GameDataLoader.PreviewKey, !SessionState.GetBool(GameDataLoader.PreviewKey, false));
        }

        [MenuItem(MenuPath, true)]
        private static bool Validate()
        {
            Menu.SetChecked(MenuPath, SessionState.GetBool(GameDataLoader.PreviewKey, false));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
