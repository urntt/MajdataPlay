using MajdataPlay.Scenes.Game;
using MajdataPlay.Scenes.List;
using MajdataPlay.Scenes.Result;
using MajdataPlay.Settings;
using NUnit.Framework;

#nullable enable
namespace MajdataPlay.Tests.Game.Global
{
    /// <summary>
    /// Covers when a scene transition draws the light cover of the touch interface instead of the classic transition
    /// (<see cref="SceneTransitionStyle"/>), how opaque the cover is, and when the chart loading screen gives up waiting
    /// (<see cref="ListLoadingScreen.ShouldFadeOut"/>).
    /// </summary>
    public class SceneTransitionStyleTests
    {
        /// <summary>Checks that the classic style always keeps the classic transition.</summary>
        [Test]
        public void ShouldUseLight_ClassicStyle_NeverLight()
        {
            Assert.That(SceneTransitionStyle.ShouldUseLight(false, true, true, true), Is.False);
            Assert.That(SceneTransitionStyle.ShouldUseLight(false, false, false, false), Is.False);
        }

        /// <summary>Checks that with the touch interface, leaving a touch page or the chart loading screen uses the light cover.</summary>
        [Test]
        public void ShouldUseLight_TouchPageOrLoadingScreen_Light()
        {
            Assert.That(SceneTransitionStyle.ShouldUseLight(true, true, false, false), Is.True);
            Assert.That(SceneTransitionStyle.ShouldUseLight(true, false, true, false), Is.True);
        }

        /// <summary>Checks that with the touch interface, entering a touch page uses the light cover and anything else does not.</summary>
        [Test]
        public void ShouldUseLight_NextScene_DecidesWithoutTouchPage()
        {
            Assert.That(SceneTransitionStyle.ShouldUseLight(true, false, false, true), Is.True);
            Assert.That(SceneTransitionStyle.ShouldUseLight(true, false, false, false), Is.False);
        }

        /// <summary>Checks which scenes show a touch page: the song list, the settings and the results of a normal game.</summary>
        [Test]
        public void IsTouchScene_ListSettingAndNormalResult()
        {
            var touch = ListStyleOption.List;

            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.List, touch, null), Is.True);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Setting, touch, null), Is.True);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Result, touch, GameMode.Normal), Is.True);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Result, touch, GameMode.Dan), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Result, touch, GameMode.Practice), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Result, touch, null), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Game, touch, GameMode.Normal), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Login, touch, null), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Empty, touch, null), Is.False);
        }

        /// <summary>Checks that no scene shows a touch page with the classic style.</summary>
        [Test]
        public void IsTouchScene_ClassicStyle_None()
        {
            var classic = ListStyleOption.Cover;

            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.List, classic, null), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Setting, classic, null), Is.False);
            Assert.That(SceneTransitionStyle.IsTouchScene(MajScenes.Result, classic, GameMode.Normal), Is.False);
        }

        /// <summary>Checks that the touch result page is used only for normal games with the touch interface.</summary>
        [Test]
        public void ResultBrowser_IsUsedFor_NormalTouchGamesOnly()
        {
            Assert.That(ResultBrowser.IsUsedFor(GameMode.Normal, ListStyleOption.List), Is.True);
            Assert.That(ResultBrowser.IsUsedFor(GameMode.Dan, ListStyleOption.List), Is.False);
            Assert.That(ResultBrowser.IsUsedFor(GameMode.Practice, ListStyleOption.List), Is.False);
            Assert.That(ResultBrowser.IsUsedFor(GameMode.Normal, ListStyleOption.Cover), Is.False);
        }

        /// <summary>
        /// Checks that the cover is transparent while the transition is open, opaque under a touch page as soon as the transition
        /// starts, and follows the progress otherwise.
        /// </summary>
        [Test]
        public void GetCoverAlpha_FollowsProgressUnlessUnderTouchPage()
        {
            Assert.That(SceneTransitionStyle.GetCoverAlpha(0f, true), Is.EqualTo(0f));
            Assert.That(SceneTransitionStyle.GetCoverAlpha(0f, false), Is.EqualTo(0f));
            Assert.That(SceneTransitionStyle.GetCoverAlpha(0.01f, true), Is.EqualTo(1f));
            Assert.That(SceneTransitionStyle.GetCoverAlpha(0.4f, false), Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(SceneTransitionStyle.GetCoverAlpha(1f, false), Is.EqualTo(1f));
        }

        /// <summary>
        /// Checks that the loading screen shown by Play Again on the result page waits while the result scene closes, instead of
        /// fading out at once because the scene is not the song list.
        /// </summary>
        [Test]
        public void ShouldFadeOut_StaysInStartScene_Waits()
        {
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.Result, MajScenes.Result, false, 1f, 1f), Is.False);
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.List, MajScenes.List, false, 1f, 0.5f), Is.False);
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.Game, MajScenes.Game, true, 1f, 0f), Is.False);
        }

        /// <summary>Checks that the loading screen fades out when another scene than the game or the start scene is loaded.</summary>
        [Test]
        public void ShouldFadeOut_OtherScene_FadesOut()
        {
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.Login, MajScenes.Result, false, 1f, 1f), Is.True);
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.Result, MajScenes.List, false, 1f, 1f), Is.True);
        }

        /// <summary>Checks that the loading screen fades out once the game has been left again.</summary>
        [Test]
        public void ShouldFadeOut_GameLeft_FadesOut()
        {
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.List, MajScenes.List, true, 2f, 1f), Is.True);
        }

        /// <summary>
        /// Checks that the loading screen fades out when the transition opened again without a scene switch, or when loading takes
        /// too long, even in the game.
        /// </summary>
        [Test]
        public void ShouldFadeOut_Timeouts_FadeOut()
        {
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.List, MajScenes.List, false, 6f, 0.2f), Is.True);
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.List, MajScenes.List, false, 6f, 1f), Is.False);
            Assert.That(ListLoadingScreen.ShouldFadeOut(MajScenes.Game, MajScenes.List, true, 61f, 1f), Is.True);
        }
    }
}
