#nullable enable
using System;

namespace MajdataPlay.Scenes.Game.Lane
{
    /// <summary>
    /// Plans the replay shown during the falling-mode resume countdown: the music and the notes not yet hit are played again
    /// from a little before the pause point, without judging, so that the countdown ends exactly where the game was paused.
    /// </summary>
    /// <remarks>
    /// The countdown always lasts <see cref="COUNTDOWN_SEC"/>. When less than that has been played since the music started, the
    /// replay starts where the music starts and the countdown first waits, frozen, for the rest.
    /// </remarks>
    internal static class LaneResumeReplay
    {
        /// <summary>
        /// The length of the resume countdown in seconds, which is also the longest replay.
        /// </summary>
        public const float COUNTDOWN_SEC = 3f;

        /// <summary>
        /// Gets where the replay starts and how long the countdown waits before it.
        /// </summary>
        /// <param name="pausedSec">The game time the game was paused at.</param>
        /// <param name="earliestSec">The earliest game time the replay can start at: where the music starts.</param>
        /// <param name="countdownSec">The length of the countdown.</param>
        /// <param name="replayStartSec">The game time the replay starts at, never after <paramref name="pausedSec"/>.</param>
        /// <param name="waitSec">How long the countdown stays frozen before the replay starts.</param>
        public static void GetWindow(float pausedSec, float earliestSec, float countdownSec, out float replayStartSec, out float waitSec)
        {
            var countdown = Math.Max(countdownSec, 0f);
            var start = Math.Max(pausedSec - countdown, earliestSec);
            replayStartSec = Math.Min(start, pausedSec);
            waitSec = countdown - (pausedSec - replayStartSec);
        }
    }
}
