using MajdataPlay.Scenes.Game;
using MajdataPlay.Scenes.List;
using MajdataPlay.Scenes.Result;
using MajdataPlay.Scenes.Setting;
using MajdataPlay.Settings;
using System;
#nullable enable
namespace MajdataPlay
{
    /// <summary>
    /// Decides whether a scene transition uses the light cover of the touch interface instead of the classic transition
    /// (the skin's loading picture behind the triangle mask), and how opaque the light cover is.
    /// </summary>
    /// <remarks>
    /// The touch pages fade with the transition progress, so whatever the transition draws shows through them. With the touch
    /// interface, every transition into or out of a touch page draws the light cover (<see cref="LightTransitionCover"/>)
    /// instead; the classic style keeps the classic transition everywhere.
    /// </remarks>
    internal static class SceneTransitionStyle
    {
        /// <summary>
        /// Gets whether the touch interface is selected (the song list style is <see cref="ListStyleOption.List"/>).
        /// </summary>
        public static bool IsTouchStyle => MajEnv.SystemSettings.Common.ListStyle == ListStyleOption.List;

        /// <summary>
        /// Gets whether a touch page (song list, settings or results) is on screen.
        /// </summary>
        public static bool IsTouchPageOpen => SongListBrowser.IsOpen || SettingBrowser.IsOpen || ResultBrowser.IsOpen;

        /// <summary>
        /// Decides from the current state whether a transition that starts now uses the light cover.
        /// </summary>
        /// <param name="nextSceneName">The scene the transition leads to, or <see langword="null"/> when it is not known yet.</param>
        /// <returns><see langword="true"/> to use the light cover; <see langword="false"/> to use the classic transition.</returns>
        public static bool ShouldUseLight(string? nextSceneName)
        {
            var isTouchStyle = IsTouchStyle;
            var isNextSceneTouch = false;
            if (isTouchStyle && nextSceneName is not null && Enum.TryParse<MajScenes>(nextSceneName, out var nextScene))
            {
                var gameInfo = Majdata<GameInfo>.Instance;
                isNextSceneTouch = IsTouchScene(nextScene, ListStyleOption.List, gameInfo?.Mode);
            }
            return ShouldUseLight(isTouchStyle, IsTouchPageOpen, ListLoadingScreen.IsShowing, isNextSceneTouch);
        }

        /// <summary>
        /// Decides whether a transition uses the light cover.
        /// </summary>
        /// <param name="isTouchStyle">Whether the touch interface is selected.</param>
        /// <param name="isTouchPageOpen">Whether a touch page is on screen as the transition starts.</param>
        /// <param name="isLoadingScreenShowing">Whether the light loading screen of a chart (<see cref="ListLoadingScreen"/>) is shown.</param>
        /// <param name="isNextSceneTouch">Whether the scene the transition leads to shows a touch page.</param>
        /// <returns><see langword="true"/> to use the light cover; <see langword="false"/> to use the classic transition.</returns>
        public static bool ShouldUseLight(bool isTouchStyle, bool isTouchPageOpen, bool isLoadingScreenShowing, bool isNextSceneTouch)
        {
            if (!isTouchStyle)
            {
                return false;
            }
            return isTouchPageOpen || isLoadingScreenShowing || isNextSceneTouch;
        }

        /// <summary>
        /// Gets whether a scene shows a touch page when it is entered.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="style">The selected song list style.</param>
        /// <param name="gameMode">The mode of the current game, which decides the result page; <see langword="null"/> when there is no game.</param>
        /// <returns><see langword="true"/> when the scene shows a touch page.</returns>
        public static bool IsTouchScene(MajScenes scene, ListStyleOption style, GameMode? gameMode)
        {
            if (style != ListStyleOption.List)
            {
                return false;
            }
            return scene switch
            {
                MajScenes.List or MajScenes.Setting => true,
                MajScenes.Result => gameMode is GameMode mode && ResultBrowser.IsUsedFor(mode, style),
                _ => false,
            };
        }

        /// <summary>
        /// Gets how opaque the light cover is during a light transition.
        /// </summary>
        /// <remarks>
        /// Under a touch page the cover is opaque as soon as the transition starts: the page fades by itself, and an opaque page
        /// of the same color under it keeps the fade from dimming halfway. Anything else, such as the game, fades into the cover
        /// with the transition progress.
        /// </remarks>
        /// <param name="progress">The transition progress: 0 when fully open, 1 when fully closed.</param>
        /// <param name="isTouchPageOpen">Whether a touch page is on screen.</param>
        /// <returns>The opacity of the cover, from 0 to 1.</returns>
        public static float GetCoverAlpha(float progress, bool isTouchPageOpen)
        {
            if (progress <= 0f)
            {
                return 0f;
            }
            if (isTouchPageOpen)
            {
                return 1f;
            }
            return Math.Min(progress, 1f);
        }
    }
}
