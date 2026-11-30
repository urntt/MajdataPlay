using MajdataPlay.Scenes.Game.Lane;
using NUnit.Framework;

#nullable enable
namespace MajdataPlay.Tests.Game.GamePlay.Lane
{
    /// <summary>
    /// Checks where the falling-mode resume replay starts and how long the countdown waits before it
    /// (<see cref="LaneResumeReplay.GetWindow"/>).
    /// </summary>
    public class LaneResumeReplayTests
    {
        /// <summary>Checks that a pause in the middle of a song replays the whole countdown without waiting.</summary>
        [Test]
        public void GetWindow_MidSong_ReplaysTheWholeCountdown()
        {
            LaneResumeReplay.GetWindow(42.5f, 0f, LaneResumeReplay.COUNTDOWN_SEC, out var replayStart, out var wait);

            Assert.That(replayStart, Is.EqualTo(39.5f).Within(1e-5f));
            Assert.That(wait, Is.EqualTo(0f).Within(1e-5f));
        }

        /// <summary>
        /// Checks that a pause soon after the music started replays from where the music starts and waits first, so the
        /// countdown still lasts three seconds.
        /// </summary>
        [Test]
        public void GetWindow_SoonAfterStart_ReplaysFromTheMusicStartAndWaits()
        {
            LaneResumeReplay.GetWindow(1.25f, 0.5f, LaneResumeReplay.COUNTDOWN_SEC, out var replayStart, out var wait);

            Assert.That(replayStart, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(wait, Is.EqualTo(2.25f).Within(1e-5f));
            Assert.That(wait + (1.25f - replayStart), Is.EqualTo(LaneResumeReplay.COUNTDOWN_SEC).Within(1e-5f));
        }

        /// <summary>Checks that a pause point before the music start replays nothing and waits for the whole countdown.</summary>
        [Test]
        public void GetWindow_BeforeTheMusicStart_WaitsForTheWholeCountdown()
        {
            LaneResumeReplay.GetWindow(0.2f, 0.5f, LaneResumeReplay.COUNTDOWN_SEC, out var replayStart, out var wait);

            Assert.That(replayStart, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(wait, Is.EqualTo(LaneResumeReplay.COUNTDOWN_SEC).Within(1e-5f));
        }
    }
}
