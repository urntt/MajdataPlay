using System;
using System.Collections;
using System.Collections.Generic;
using MajdataPlay.IO;
using MajdataPlay.Numerics;
using MajdataPlay.Scenes.Game.Lane;
using MajdataPlay.Scenes.Game.Notes.Controllers;
using MajdataPlay.Tests;
using MajdataPlay.Tests.Game.Notes.PlayMode.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

#nullable enable
namespace MajdataPlay.Tests.Game.Notes.PlayMode
{
    /// <summary>
    /// Covers the falling-mode input of <see cref="NoteManager"/>: lane presses carry their touch-down time like the button and
    /// sensor clicks, and the sensor clicks of one input frame are offered only once.
    /// </summary>
    public class NoteManagerLaneInputTests
    {
        /// <summary>The chart time of the frame that delivers the press, in seconds.</summary>
        private const float FrameTime = 1f;

        /// <summary>The frame period used to build the two chart clock samples, in seconds.</summary>
        private const double FramePeriod = 0.016;

        /// <summary>The gameplay objects of the current test.</summary>
        private GameplayRig _rig = null!;

        /// <summary>The camera that was registered before the test, restored afterwards.</summary>
        private Camera? _previousCamera;

        /// <summary>Gets the note manager under test.</summary>
        private NoteManager Manager => _rig.NoteManager;

        /// <summary>Builds the gameplay objects, lets Unity run their Start messages and switches the manager to falling mode.</summary>
        /// <returns>The setup coroutine.</returns>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Without a camera the lane input reads no pointers, so the tests supply the presses themselves.
            _previousCamera = SceneSwitcher.MainCamera;
            SceneSwitcher.MainCamera = null!;
            _rig = new GameplayRig();
            yield return null;
            PrivateMember.SetField(Manager, "_isLaneMode", true);
        }

        /// <summary>Destroys the gameplay objects and restores the global state.</summary>
        [TearDown]
        public void TearDown()
        {
            _rig.Dispose();
            SceneSwitcher.MainCamera = _previousCamera!;
        }

        /// <summary>Checks that a dated lane press judges at the moment the finger touched down, and only once.</summary>
        [Test]
        public void DatedLanePress_JudgesAtThePressTime()
        {
            var pressTicks = StepTwoFrames(0.008);
            AddLaneClick(3, pressTicks);
            var window = CreateWindow(FrameTime - 0.15f, FrameTime + 0.15f);

            Assert.That(Manager.TryUseLaneClick(3, FrameTime, FrameTime, window, out var judgeSec), Is.True);
            Assert.That(judgeSec, Is.EqualTo(FrameTime - 0.008f).Within(0.0001f));
            Assert.That(Manager.TryUseLaneClick(3, FrameTime, FrameTime, window, out _), Is.False, "a press is used once");
        }

        /// <summary>Checks that a dated press outside a note's window is not used up and stays available to another note.</summary>
        [Test]
        public void DatedLanePress_OutsideTheWindowIsKeptForAnotherNote()
        {
            var pressTicks = StepTwoFrames(0.008);
            AddLaneClick(3, pressTicks);
            var lateWindow = CreateWindow(FrameTime, FrameTime + 0.15f);
            var window = CreateWindow(FrameTime - 0.15f, FrameTime + 0.15f);

            Assert.That(Manager.TryUseLaneClick(3, FrameTime + 0.1f, FrameTime, lateWindow, out _), Is.False);
            Assert.That(Manager.TryUseLaneClick(3, FrameTime, FrameTime, window, out var judgeSec), Is.True);
            Assert.That(judgeSec, Is.EqualTo(FrameTime - 0.008f).Within(0.0001f));
        }

        /// <summary>Checks that a press without a timestamp judges at the frame time, as undated button and sensor clicks do.</summary>
        [Test]
        public void UndatedLanePress_JudgesAtTheFrameTime()
        {
            StepTwoFrames(0.008);
            AddLaneClick(3, 0);
            var lateWindow = CreateWindow(FrameTime + 0.1f, FrameTime + 0.15f);

            Assert.That(Manager.TryUseLaneClick(3, FrameTime, FrameTime, lateWindow, out var judgeSec), Is.True,
                        "an undated press cannot be checked against the window");
            Assert.That(judgeSec, Is.EqualTo(FrameTime));
        }

        /// <summary>Checks that publishing the same input frame again does not offer its sensor clicks a second time.</summary>
        [Test]
        public void LaneSensorClicks_AreOfferedOncePerInputFrame()
        {
            var clicks = new InputClickFrame();
            clicks.GetSensorBuffer((int)SensorArea.C).Add(0);
            clicks.GetSensorBuffer((int)SensorArea.C).Add(0);
            var view = clicks.AsReadOnly();

            Manager.OnPreUpdate(view);
            Assert.That(Manager.IsSensorClickedInThisFrame(SensorArea.C), Is.True);
            Assert.That(Manager.TryUseSensorClickEvent(SensorArea.C), Is.True);

            Manager.OnPreUpdate(view);
            Assert.That(Manager.IsSensorClickedInThisFrame(SensorArea.C), Is.False);
            Assert.That(Manager.TryUseSensorClickEvent(SensorArea.C), Is.False);

            clicks.Clear();
            clicks.GetSensorBuffer((int)SensorArea.C).Add(0);
            Manager.OnPreUpdate(clicks.AsReadOnly());
            Assert.That(Manager.TryUseSensorClickEvent(SensorArea.C), Is.True);
        }

        /// <summary>Runs two frames whose clock samples let a press in the second frame be mapped onto chart time.</summary>
        /// <param name="pressBeforeFrameSec">How long before the second frame's sample the press happens, in seconds.</param>
        /// <returns>The input-clock timestamp of the press.</returns>
        private long StepTwoFrames(double pressBeforeFrameSec)
        {
            var previousTicks = InputClock.Now;
            var frameTicks = previousTicks + (long)Math.Round(FramePeriod * InputClock.Frequency);
            var pressTicks = frameTicks - (long)Math.Round(pressBeforeFrameSec * InputClock.Frequency);
            _rig.Step(FrameTime - (float)FramePeriod, previousTicks);
            _rig.Step(FrameTime, frameTicks);
            return pressTicks;
        }

        /// <summary>Adds a new press on a lane to the lane input of the current frame.</summary>
        /// <param name="lane">The lane the finger is in, 1 to 8.</param>
        /// <param name="ticks">The input-clock time of the press, or zero when it cannot be dated.</param>
        private void AddLaneClick(int lane, long ticks)
        {
            var laneInput = PrivateMember.GetField<LaneInputProvider>(Manager, "_laneInput");
            var clicks = PrivateMember.GetField<List<LaneInputProvider.LaneClick>>(laneInput, "_clicks");
            clicks.Add(new LaneInputProvider.LaneClick()
            {
                Lane = lane,
                IsInJudgeBand = true,
                Ticks = ticks
            });
        }

        /// <summary>Creates a closed judge window.</summary>
        /// <param name="start">The earliest chart time in seconds.</param>
        /// <param name="end">The latest chart time in seconds.</param>
        /// <returns>The window.</returns>
        private static Range<float>? CreateWindow(float start, float end)
        {
            return new Range<float>(start, end, ContainsType.Closed);
        }
    }
}
