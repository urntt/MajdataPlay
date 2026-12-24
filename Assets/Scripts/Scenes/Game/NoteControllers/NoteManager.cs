using Cysharp.Threading.Tasks;
using MajdataPlay.Diagnostics;
using MajdataPlay.Editor;
using MajdataPlay.IO;
using MajdataPlay.Numerics;
using MajdataPlay.Scenes.Game.Buffers;
using MajdataPlay.Scenes.Game.Lane;
using MajdataPlay.Settings;
using MajdataPlay.UnsafeKit;
using MajdataPlay.Utils;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Security.Policy;
using Unity.IL2CPP.CompilerServices;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Profiling;

#nullable enable
namespace MajdataPlay.Scenes.Game.Notes.Controllers
{
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    internal class NoteManager : MonoBehaviour
    {

        TapUpdater _tapUpdater;
        HoldUpdater _holdUpdater;
        SlideUpdater _slideUpdater;
        TouchUpdater _touchUpdater;
        TouchHoldUpdater _touchHoldUpdater;
        EachLineUpdater _eachLineUpdater;
        SlideOKUpdater _slideOKUpdater;

        readonly int[] _noteCurrentIndex = new int[8];
        readonly int[] _touchCurrentIndex = new int[33];

        [ReadOnlyField]
        [SerializeField]
        double _preUpdateElapsedMs = 0;
        [ReadOnlyField]
        [SerializeField]
        double _updateElapsedMs = 0;
        [ReadOnlyField]
        [SerializeField]
        double _fixedUpdateElapsedMs = 0;
        [ReadOnlyField]
        [SerializeField]
        double _lateUpdateElapsedMs = 0;

        //DJAuto
        readonly SwitchStatus[] _btnStatusInNextFrame = new SwitchStatus[8];
        readonly SwitchStatus[] _btnStatusInThisFrame = new SwitchStatus[8];
        readonly SwitchStatus[] _btnStatusInPreviousFrame = new SwitchStatus[8];
        //DJAuto
        readonly SwitchStatus[] _sensorStatusInNextFrame = new SwitchStatus[33];
        readonly SwitchStatus[] _sensorStatusInThisFrame = new SwitchStatus[33];
        readonly SwitchStatus[] _sensorStatusInPreviousFrame = new SwitchStatus[33];

        INoteTimeProvider? _noteTimeProvider;

        /// <summary>Physical sources reserved by every active hold during the current judgment pass.</summary>
        private ulong _holdSources;

        /// <summary>Held contacts that still belong to a note until their original press ends.</summary>
        private ulong _heldUntilRelease;

        /// <summary>Input reset generation that owns the retained contacts.</summary>
        private uint _holdGeneration;

        /// <summary>The most recently received real input frame.</summary>
        private InputClickFrame.View _frameClicks;

        /// <summary>The input frame that was published globally when the chart was cleared.</summary>
        private InputClickFrame.View _discardedClicks;

        /// <summary>Prevents cleared input frames from being reused until a fresh one arrives.</summary>
        private bool _inputCleared;

        /// <summary>The next click to consume for each gameplay button.</summary>
        private readonly int[] _buttonClickCursors = new int[InputClickFrame.ButtonCount];

        /// <summary>The next click to consume for each logical sensor.</summary>
        private readonly int[] _sensorClickCursors = new int[InputClickFrame.SensorCount];

        /// <summary>A single simulated click with no device timestamp.</summary>
        private static readonly IReadOnlyList<long> s_simulatedClick = new long[1];

#if !(UNITY_ANDROID || UNITY_IOS)
        static bool _isUseButtonRingForTouch = false;
#endif

        // 下落式模式
        bool _isLaneMode = false;
        readonly LaneInputProvider _laneInput = new();
        readonly bool[] _isPhysicalBtnOnInThisFrame = new bool[8];
        readonly bool[] _isPhysicalBtnClickedInThisFrame = new bool[8];
        readonly bool[] _isPhysicalSensorOnInThisFrame = new bool[33];
        readonly bool[] _isPhysicalSensorClickedInThisFrame = new bool[33];
        /// <summary>
        /// 下落式：本次更新各传感器可用的点击时间戳，实体传感器的点击在前，悬空 Touch 区的点击（没有时间戳，记为 0）在后
        /// </summary>
        readonly List<long>[] _laneSensorClicks = CreateLaneSensorClicks();
        // Slide 保持原样：外圈星星头可用的圆形传感器点击（触摸进入加实体传感器按下）及本帧已用次数
        readonly int[] _laneCircleClickedCount = new int[33];
        readonly int[] _laneCircleUsedCount = new int[33];
        // 每列音符的判定时刻（按队列序号），用于把轨道点击分给离判定时刻最近的音符
        readonly Dictionary<long, float>[] _laneNoteTimings = CreateLaneNoteTimings();
        // 本帧打 Slide 检查点用的手指：轨道触摸加上实体按键按住列的中心
        LaneFinger[] _laneSlideFingers = new LaneFinger[16];
        int _laneSlideFingerCount = 0;
        // 扫键保护：本帧各条进行中星星报告的、正在打它的手指，下一帧交给轨道输入
        readonly List<int> _pendingLaneGuardKeys = new(8);
        int[] _laneGuardKeys = new int[8];
        int _laneGuardCount = 0;
        // 扫键保护：本帧各条进行中星星的按下范围（横坐标），下一帧交给轨道输入，用来认定新按下的手指是否在打星星
        readonly List<float> _pendingLaneStarZones = new(8);
        float[] _laneStarZones = new float[8];
        int _laneStarZoneCount = 0;
        /// <summary>
        /// 两列的音符离判定时刻差不多时（在此范围内），轨道点击优先给手指所在的列
        /// </summary>
        const float LANE_CLICK_PRIMARY_BIAS_SEC = 0.05f;
        /// <summary>
        /// 与 Tap 的 Good 判定区间相同，超出的音符不参与分配
        /// </summary>
        const float LANE_CLICK_CANDIDATE_RANGE_SEC = 0.15f;

        const string SENSOR_IS_NULL = "Sensor index requested by Note is null";
        const string SENSOR_OUT_OF_RANGE = "Sensor index requested by Note is out of range";
        const string BUTTON_IS_NULL = "Button index requested by Note is null";
        const string BUTTON_OUT_OF_RANGE = "Button index requested by Note is out of range";
        /// <summary>
        /// 本局是否自动播放：初始值取设置，开始后改用本局实际的 Mod 信息（段位等可能覆盖设置）
        /// </summary>
        bool USERSETTING_IS_AUTOPLAY = (MajEnv.SystemSettings?.Mod.AutoPlay ?? AutoplayModeOption.Disable) != AutoplayModeOption.Disable;

        void Awake()
        {
            Majdata<NoteManager>.Instance = this;

            Array.Fill(_btnStatusInNextFrame, SwitchStatus.Off);
            Array.Fill(_btnStatusInThisFrame, SwitchStatus.Off);
            Array.Fill(_btnStatusInPreviousFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInNextFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInThisFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInPreviousFrame, SwitchStatus.Off);
            Array.Fill(_noteCurrentIndex, 0);
            Array.Fill(_touchCurrentIndex, 0);
            //InputManager.BindAnyArea(OnAnyAreaTrigger);
        }
        void Start()
        {
            _tapUpdater = Majdata<TapUpdater>.Instance!;
            _holdUpdater = Majdata<HoldUpdater>.Instance!;
            _slideUpdater = Majdata<SlideUpdater>.Instance!;
            _touchUpdater = Majdata<TouchUpdater>.Instance!;
            _touchHoldUpdater = Majdata<TouchHoldUpdater>.Instance!;
            _eachLineUpdater = Majdata<EachLineUpdater>.Instance!;
            _slideOKUpdater = Majdata<SlideOKUpdater>.Instance!;
#if !(UNITY_ANDROID || UNITY_IOS)
            _isUseButtonRingForTouch = Majdata<INoteController>.Instance?.ModInfo.ButtonRingForTouch ?? false;
#endif
            if (Majdata<INoteController>.Instance is INoteController noteController)
            {
                USERSETTING_IS_AUTOPLAY = noteController.ModInfo.AutoPlay != AutoplayModeOption.Disable;
            }
            _isLaneMode = LaneMode.IsEnabled;
        }
        void OnDestroy()
        {
            Majdata<NoteManager>.Free();
        }

        /// <summary>Reads the published input frame and prepares the note updaters.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void OnPreUpdate()
        {
            OnPreUpdate(InputManager.ClicksInThisFrame);
        }

        /// <summary>Reads an input frame and prepares the note updaters.</summary>
        /// <param name="clicks">The read-only input frame for real gameplay.</param>
        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        internal void OnPreUpdate(InputClickFrame.View clicks)
        {
            using (UnityProfiler.Create("NoteManager.OnPreUpdate"))
            {
                // Rebuild reservations from live notes so ending or recycling a note needs no unregister.
                _holdSources = 0;
                if (USERSETTING_IS_AUTOPLAY)
                {
                    Array.Clear(_buttonClickCursors, 0, _buttonClickCursors.Length);
                    Array.Clear(_sensorClickCursors, 0, _sensorClickCursors.Length);
                    AutoplayIOUpdate();
                }
                else
                {
                    var isFreshFrame = false;
                    if (!_frameClicks.IsSameFrame(in clicks) &&
                        (!_inputCleared || !_discardedClicks.IsSameFrame(in clicks)))
                    {
                        _frameClicks = clicks;
                        _inputCleared = false;
                        Array.Clear(_buttonClickCursors, 0, _buttonClickCursors.Length);
                        Array.Clear(_sensorClickCursors, 0, _sensorClickCursors.Length);
                        isFreshFrame = true;
                    }
                    if (_isLaneMode)
                    {
                        LaneIOUpdate(isFreshFrame);
                    }
                    else
                    {
                        GameIOUpdate();
                    }
                }
                _tapUpdater.OnPreUpdate();
                _holdUpdater.OnPreUpdate();
                _slideUpdater.OnPreUpdate();
                _touchUpdater.OnPreUpdate();
                _touchHoldUpdater.OnPreUpdate();
                _eachLineUpdater.OnPreUpdate();
#if UNITY_EDITOR || DEBUG
                _preUpdateElapsedMs = 0;
                _preUpdateElapsedMs += _tapUpdater.PreUpdateElapsedMs;
                _preUpdateElapsedMs += _holdUpdater.PreUpdateElapsedMs;
                _preUpdateElapsedMs += _slideUpdater.PreUpdateElapsedMs;
                _preUpdateElapsedMs += _touchUpdater.PreUpdateElapsedMs;
                _preUpdateElapsedMs += _touchHoldUpdater.PreUpdateElapsedMs;
                _preUpdateElapsedMs += _eachLineUpdater.PreUpdateElapsedMs;
#endif
            }
        }
        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void OnUpdate()
        {
            using (UnityProfiler.Create("NoteManager.OnUpdate"))
            {
                _tapUpdater.OnUpdate();
                _holdUpdater.OnUpdate();
                _slideUpdater.OnUpdate();
                _touchUpdater.OnUpdate();
                _touchHoldUpdater.OnUpdate();
                _eachLineUpdater.OnUpdate();
                _slideOKUpdater.OnUpdate();
#if UNITY_EDITOR || DEBUG
                _updateElapsedMs = 0;
                _updateElapsedMs += _tapUpdater.UpdateElapsedMs;
                _updateElapsedMs += _holdUpdater.UpdateElapsedMs;
                _updateElapsedMs += _slideUpdater.UpdateElapsedMs;
                _updateElapsedMs += _touchUpdater.UpdateElapsedMs;
                _updateElapsedMs += _touchHoldUpdater.UpdateElapsedMs;
                _updateElapsedMs += _eachLineUpdater.UpdateElapsedMs;
                _updateElapsedMs += _slideOKUpdater.UpdateElapsedMs;
#endif
            }
        }
        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void OnLateUpdate()
        {
            using (UnityProfiler.Create("NoteManager.OnLateUpdate"))
            {
                _tapUpdater.OnLateUpdate();
                _holdUpdater.OnLateUpdate();
                _slideUpdater.OnLateUpdate();
                _touchUpdater.OnLateUpdate();
                _touchHoldUpdater.OnLateUpdate();
                _eachLineUpdater.OnLateUpdate();
                _slideOKUpdater.OnLateUpdate();
#if UNITY_EDITOR || DEBUG
                _lateUpdateElapsedMs = 0;
                _lateUpdateElapsedMs += _tapUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _holdUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _slideUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _touchUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _touchHoldUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _eachLineUpdater.LateUpdateElapsedMs;
                _lateUpdateElapsedMs += _slideOKUpdater.LateUpdateElapsedMs;
#endif
            }
        }
        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void OnFixedUpdate()
        {
            using (UnityProfiler.Create("NoteManager.OnFixedUpdate"))
            {
                _tapUpdater.OnFixedUpdate();
                _holdUpdater.OnFixedUpdate();
                _slideUpdater.OnFixedUpdate();
                _touchUpdater.OnFixedUpdate();
                _touchHoldUpdater.OnFixedUpdate();
                _eachLineUpdater.OnFixedUpdate();
#if UNITY_EDITOR || DEBUG
                _fixedUpdateElapsedMs = 0;
                _fixedUpdateElapsedMs += _tapUpdater.FixedUpdateElapsedMs;
                _fixedUpdateElapsedMs += _holdUpdater.FixedUpdateElapsedMs;
                _fixedUpdateElapsedMs += _slideUpdater.FixedUpdateElapsedMs;
                _fixedUpdateElapsedMs += _touchUpdater.FixedUpdateElapsedMs;
                _fixedUpdateElapsedMs += _touchHoldUpdater.FixedUpdateElapsedMs;
                _fixedUpdateElapsedMs += _eachLineUpdater.FixedUpdateElapsedMs;
#endif
            }
        }
        /// <summary>Reserves the physical sources that can judge this hold without consuming gameplay clicks.</summary>
        /// <param name="sensor">The already rotated touch area of the note.</param>
        /// <param name="button">The corresponding ring button when it can also judge this note.</param>
        internal void ReportHoldInput(SensorArea sensor, ButtonZone? button)
        {
            _holdSources |= UiInputSource.From(sensor).Bit;
            if (button is { } zone)
            {
                _holdSources |= UiInputSource.From(zone).Bit;
            }
        }

        /// <summary>Blocks note input for UI commands, including a hold that outlasts its note tail.</summary>
        /// <param name="context">The scene dispatch following the current judgment pass.</param>
        internal void BlockUiInput(ref UiInputContext context)
        {
            if (!context.Frame.IsValid)
            {
                return;
            }
            if (_holdGeneration != context.Frame.Generation)
            {
                _holdGeneration = context.Frame.Generation;
                _heldUntilRelease = 0;
            }
            var blocked = _holdSources | (_heldUntilRelease & ~context.Frame.PressedSources);
            _heldUntilRelease = blocked & context.Frame.HeldSources;
            context.BlockSources(blocked);
        }

        public async UniTask InitAsync()
        {
            _holdSources = 0;
            _heldUntilRelease = 0;
            _tapUpdater.Init();
            _holdUpdater.Init();
            _slideUpdater.Init();
            _touchUpdater.Init();
            _touchHoldUpdater.Init();
            _eachLineUpdater.Init();
            _slideOKUpdater.Init();
        }
        internal void Clear()
        {
            _holdSources = 0;
            _heldUntilRelease = 0;
            //_tapUpdater.Clear();
            //_holdUpdater.Clear();
            //_slideUpdater.Clear();
            //_touchUpdater.Clear();
            //_touchHoldUpdater.Clear();
            //_eachLineUpdater.Clear();

            Array.Fill(_btnStatusInNextFrame, SwitchStatus.Off);
            Array.Fill(_btnStatusInThisFrame, SwitchStatus.Off);
            Array.Fill(_btnStatusInPreviousFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInNextFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInThisFrame, SwitchStatus.Off);
            Array.Fill(_sensorStatusInPreviousFrame, SwitchStatus.Off);
            _discardedClicks = InputManager.ClicksInThisFrame;
            _inputCleared = true;
            Array.Fill(_noteCurrentIndex, 0);
            Array.Fill(_touchCurrentIndex, 0);
            _laneInput.Clear();
            foreach (var timings in _laneNoteTimings)
            {
                timings.Clear();
            }
            foreach (var sensorClicks in _laneSensorClicks)
            {
                sensorClicks.Clear();
            }
            _laneSlideFingerCount = 0;
            _pendingLaneGuardKeys.Clear();
            _laneGuardCount = 0;
            _pendingLaneStarZones.Clear();
            _laneStarZoneCount = 0;
        }
        public void ResetCounter()
        {
            for (var i = 0; i < 8; i++)
            {
                _noteCurrentIndex[i] = 0;
            }
            for (var i = 0; i < 33; i++)
            {
                _touchCurrentIndex[i] = 0;
            }
        }

        /// <summary>Gets the chart clock that maps press timestamps onto chart time.</summary>
        INoteTimeProvider? NoteTimeProvider
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _noteTimeProvider ??= Majdata<INoteController>.Instance;
        }

        /// <summary>Gets the judgment time of a click and checks its window when the press could be mapped.</summary>
        /// <param name="ticks">The timestamp of the consumed click, or zero when unknown.</param>
        /// <param name="fallbackSec">The current frame's chart time.</param>
        /// <param name="inputOffsetSec">The input delay to subtract from the chart time.</param>
        /// <param name="judgeWindow">The window to check for a mapped press, or null to accept any time.</param>
        /// <param name="seconds">The judgment time after applying the input delay.</param>
        /// <returns>Whether the click can be judged.</returns>
        bool TryGetClickJudgeTime(long ticks, float fallbackSec, float inputOffsetSec, in Range<float>? judgeWindow, out float seconds)
        {
            var provider = ticks != 0 && MajEnv.SystemSettings.Debug.InputTimestampJudge ? NoteTimeProvider : null;
            if (provider is null || !provider.TryGetMusicTimeAt(ticks, out seconds))
            {
                seconds = fallbackSec - inputOffsetSec;
                return true;
            }

            seconds -= inputOffsetSec;
            return judgeWindow is not { } range || range.InRange(seconds);
        }
        /// <summary>Updates the held states used by gameplay and slide checks.</summary>
        private void GameIOUpdate()
        {
            InputManager.ButtonStatusInPreviousFrame[..InputClickFrame.ButtonCount].CopyTo(_btnStatusInPreviousFrame);
            InputManager.ButtonStatusInThisFrame[..InputClickFrame.ButtonCount].CopyTo(_btnStatusInThisFrame);
            InputManager.SensorStatusInPreviousFrame.CopyTo(_sensorStatusInPreviousFrame);
            InputManager.SensorStatusInThisFrame.CopyTo(_sensorStatusInThisFrame);

#if !(UNITY_ANDROID || UNITY_IOS)
            if (_isUseButtonRingForTouch)
            {
                for (var i = 0; i < InputClickFrame.ButtonCount; i++)
                {
                    _sensorStatusInThisFrame[i] |= _btnStatusInThisFrame[i];
                }
            }
#endif
        }

        /// <summary>
        /// 下落式模式：实体按键（键盘、按键环、手柄）与轨道触摸合并为按键状态，悬空 Touch 区合并为传感器状态。
        /// 轨道触摸的点击不计入按键点击，由 <see cref="TryUseLaneClick"/> 另行分配，
        /// 因为一次按下可以打所在列或相邻列，但只能用一次。
        /// 屏幕触摸到圆形传感器的映射已由 InputManager.SuppressTouchPanelSimulation 关闭。
        /// </summary>
        /// <param name="isFreshFrame">
        /// Whether a new input frame arrived for this update. The physical sensor clicks of an old frame were already offered
        /// in an earlier update and are not offered again.
        /// </param>
        private void LaneIOUpdate(bool isFreshFrame)
        {
            // 上一帧星星报告的手指用于本帧的扫键保护，晚一帧可以忽略
            if (_laneGuardKeys.Length < _pendingLaneGuardKeys.Count)
            {
                _laneGuardKeys = new int[_pendingLaneGuardKeys.Count * 2];
            }
            _pendingLaneGuardKeys.CopyTo(_laneGuardKeys);
            _laneGuardCount = _pendingLaneGuardKeys.Count;
            _pendingLaneGuardKeys.Clear();
            if (_laneStarZones.Length < _pendingLaneStarZones.Count)
            {
                _laneStarZones = new float[_pendingLaneStarZones.Count * 2];
            }
            _pendingLaneStarZones.CopyTo(_laneStarZones);
            _laneStarZoneCount = _pendingLaneStarZones.Count;
            _pendingLaneStarZones.Clear();
            _laneInput.Update(SceneSwitcher.MainCamera, InputManager.SubScreenEdge, new ReadOnlySpan<int>(_laneGuardKeys, 0, _laneGuardCount),
                              new ReadOnlySpan<float>(_laneStarZones, 0, _laneStarZoneCount));

            var currentButtonStatus = InputManager.ButtonStatusInThisFrame;
            var currentSensorStatus = InputManager.SensorStatusInThisFrame;
            var laneHeld = _laneInput.LaneHeld;
            var floatSensorHeld = _laneInput.FloatSensorHeld;
            var floatSensorClickedCount = _laneInput.FloatSensorClickedCount;
            var circleSensorClickedCount = _laneInput.CircleSensorClickedCount;
            for (var i = 0; i < InputClickFrame.ButtonCount; i++)
            {
                var isPhysicalOn = currentButtonStatus[i] == SwitchStatus.On;
                _isPhysicalBtnOnInThisFrame[i] = isPhysicalOn;
                _isPhysicalBtnClickedInThisFrame[i] = isFreshFrame && GetButtonClicks(i).Count != 0;

                _btnStatusInPreviousFrame[i] = _btnStatusInThisFrame[i];
                _btnStatusInThisFrame[i] = isPhysicalOn || laneHeld[i] ? SwitchStatus.On : SwitchStatus.Off;
            }
            UpdateLaneSlideFingers();
            // 悬空 Touch 区的点击每次更新都重新生成，所以传感器点击每次都从头用起
            Array.Clear(_sensorClickCursors, 0, _sensorClickCursors.Length);
            for (var i = 0; i < InputClickFrame.SensorCount; i++)
            {
                var isPhysicalOn = currentSensorStatus[i] == SwitchStatus.On;
                var clicks = _laneSensorClicks[i];
                clicks.Clear();
                if (isFreshFrame)
                {
                    var physicalClicks = _frameClicks.GetSensorClicks(i);
                    for (var j = 0; j < physicalClicks.Count; j++)
                    {
                        clicks.Add(physicalClicks[j]);
                    }
                }
                var physicalClickedCount = clicks.Count;
#if !(UNITY_ANDROID || UNITY_IOS)
                if (_isUseButtonRingForTouch && i < InputClickFrame.ButtonCount)
                {
                    isPhysicalOn |= _isPhysicalBtnOnInThisFrame[i];
                    physicalClickedCount += _isPhysicalBtnClickedInThisFrame[i] ? 1 : 0;
                }
#endif
                for (var j = 0; j < floatSensorClickedCount[i]; j++)
                {
                    clicks.Add(0);
                }

                _sensorStatusInPreviousFrame[i] = _sensorStatusInThisFrame[i];
                _isPhysicalSensorOnInThisFrame[i] = isPhysicalOn;
                _isPhysicalSensorClickedInThisFrame[i] = physicalClickedCount != 0;
                _laneCircleClickedCount[i] = physicalClickedCount + circleSensorClickedCount[i];
                _laneCircleUsedCount[i] = 0;
                _sensorStatusInThisFrame[i] = isPhysicalOn || floatSensorHeld[i] ? SwitchStatus.On : SwitchStatus.Off;
            }
        }
        /// <summary>
        /// Creates the reusable per-sensor click lists used in falling mode.
        /// </summary>
        /// <returns>One empty list for each logical sensor.</returns>
        static List<long>[] CreateLaneSensorClicks()
        {
            var clicks = new List<long>[InputClickFrame.SensorCount];
            for (var i = 0; i < clicks.Length; i++)
            {
                clicks[i] = new List<long>(4);
            }
            return clicks;
        }
        /// <summary>
        /// Gets or sets whether judging is suspended: during the falling-mode resume replay the notes only move, and the checks slides
        /// run in their update step (autoplay, sensor and mine checks) are skipped.
        /// </summary>
        internal bool IsJudgeSuspended { get; set; } = false;
        /// <summary>
        /// 下落式暂停恢复时调用：当前按住屏幕的手指在抬起前都不参与判定
        /// </summary>
        internal void IgnoreActiveLanePointers()
        {
            _laneInput.IgnoreActivePointers();
        }
        /// <summary>
        /// 下落式 Slide：本帧可以打检查点的手指。实体按键按住某列时视为手指在该列中心，键为负数
        /// </summary>
        public ReadOnlySpan<LaneFinger> LaneSlideFingers => new ReadOnlySpan<LaneFinger>(_laneSlideFingers, 0, _laneSlideFingerCount);
        void UpdateLaneSlideFingers()
        {
            var touchFingers = _laneInput.SlideFingers;
            var capacity = touchFingers.Length + LaneLayout.LANE_COUNT;
            if (_laneSlideFingers.Length < capacity)
            {
                _laneSlideFingers = new LaneFinger[capacity * 2];
            }
            touchFingers.CopyTo(_laneSlideFingers);
            _laneSlideFingerCount = touchFingers.Length;
            for (var lane = 1; lane <= LaneLayout.LANE_COUNT; lane++)
            {
                if (_isPhysicalBtnOnInThisFrame[lane - 1])
                {
                    _laneSlideFingers[_laneSlideFingerCount++] = new LaneFinger(-lane, LaneLayout.GetLaneX(lane));
                }
            }
        }
        /// <summary>
        /// 下落式扫键保护：进行中的星星报告正在打它的手指，这些手指划过的列不扫键（同一列最多保护一根）
        /// </summary>
        /// <param name="fingerKey">手指的键，见 <see cref="LaneFinger.Key"/>；实体按键（负数）忽略</param>
        public void AddLaneGuardFinger(int fingerKey)
        {
            if (fingerKey >= 0 && !_pendingLaneGuardKeys.Contains(fingerKey))
            {
                _pendingLaneGuardKeys.Add(fingerKey);
            }
        }
        /// <summary>
        /// 下落式扫键保护：进行中的星星报告它的按下范围（星星头或星星当前位置的横坐标），下一帧在附近新按下的手指算作星星手指
        /// </summary>
        /// <param name="x">按下范围中心的横坐标（世界坐标）</param>
        public void AddLaneStarZone(float x)
        {
            _pendingLaneStarZones.Add(x);
        }
        /// <summary>
        /// Gets whether a lane finger was pressed on a star, see <see cref="LaneInputProvider.IsStarFinger"/>.
        /// </summary>
        /// <param name="fingerKey">The finger key, see <see cref="LaneFinger.Key"/>.</param>
        /// <returns>True for a star finger that is still down.</returns>
        public bool IsLaneStarFinger(int fingerKey)
        {
            return _laneInput.IsStarFinger(fingerKey);
        }
        /// <summary>
        /// Gets whether a lane finger is still down, see <see cref="LaneInputProvider.IsFingerDown"/>.
        /// </summary>
        /// <param name="fingerKey">The finger key, see <see cref="LaneFinger.Key"/>.</param>
        /// <returns>True while the finger is down.</returns>
        public bool IsLaneFingerDown(int fingerKey)
        {
            return _laneInput.IsFingerDown(fingerKey);
        }
        static Dictionary<long, float>[] CreateLaneNoteTimings()
        {
            var timings = new Dictionary<long, float>[LaneLayout.LANE_COUNT];
            for (var i = 0; i < timings.Length; i++)
            {
                timings[i] = new Dictionary<long, float>();
            }
            return timings;
        }
        /// <summary>
        /// 下落式：登记可以用轨道点击判定的 Tap/Hold 的判定时刻，用于把点击分给离判定时刻最近的音符
        /// </summary>
        public void RegisterLaneNote(TapQueueInfo queueInfo, float judgeTiming)
        {
            var keyIndex = queueInfo.KeyIndex - 1;
            if (!keyIndex.InRange(0, LaneLayout.LANE_COUNT - 1))
            {
                return;
            }
            _laneNoteTimings[keyIndex][queueInfo.Index] = judgeTiming;
        }
        /// <summary>
        /// 该列当前待判定的音符离 <paramref name="now"/> 的时间差；没有或不在判定区间内时返回 false
        /// </summary>
        /// <param name="lane">1~8</param>
        bool TryGetLaneCandidateDiff(int lane, float now, out float diff)
        {
            diff = 0f;
            if (lane is < 1 or > LaneLayout.LANE_COUNT)
            {
                return false;
            }
            if (!_laneNoteTimings[lane - 1].TryGetValue(_noteCurrentIndex[lane - 1], out var timing))
            {
                return false;
            }
            diff = MathF.Abs(now - timing);
            return diff <= LANE_CLICK_CANDIDATE_RANGE_SEC;
        }
        /// <param name="excludeIndex">不计入的按下</param>
        bool HasOtherUnusedLaneClick(int lane, int excludeIndex)
        {
            for (var i = 0; i < _laneInput.ClickCount; i++)
            {
                if (i == excludeIndex)
                {
                    continue;
                }
                var click = _laneInput.GetClick(i);
                if (!click.IsUsed && (click.Lane == lane || click.NeighborLane == lane))
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 下落式：为 <paramref name="lane"/> 上判定时刻为 <paramref name="judgeTiming"/> 的音符使用一次轨道点击。
        /// <para>一次按下可以打手指所在列或相邻列，给两列中离判定时刻更近的音符；差不多时优先给手指所在列。
        /// 另一列另有按下可用时不替它保留。同一列有多个按下可选时，优先用另一列不需要的那个。</para>
        /// <para>按下带时间戳时按按下的时刻判定（与上游的按键、传感器点击相同），不在 <paramref name="judgeWindow"/> 内的按下不用掉，留给别的音符。</para>
        /// </summary>
        /// <param name="lane">The lane of the note, 1 to 8.</param>
        /// <param name="judgeTiming">The judge time of the note in chart seconds, including the judge offset.</param>
        /// <param name="now">The chart time of this frame, used for presses that cannot be dated.</param>
        /// <param name="judgeWindow">The time range in which a dated press can judge the note, or null to accept any time.</param>
        /// <param name="judgeSec">Receives the chart time to judge the note at: the press time, or <paramref name="now"/> when the press is not dated.</param>
        /// <returns>True when a press was used for the note.</returns>
        public bool TryUseLaneClick(int lane, float judgeTiming, float now, Range<float>? judgeWindow, out float judgeSec)
        {
            judgeSec = now;
            if (!_isLaneMode)
            {
                return false;
            }
            var bestIndex = -1;
            var bestRank = int.MaxValue;
            var bestSec = now;
            for (var i = 0; i < _laneInput.ClickCount; i++)
            {
                var click = _laneInput.GetClick(i);
                if (click.IsUsed)
                {
                    continue;
                }
                var isPrimary = click.Lane == lane;
                if (!isPrimary && click.NeighborLane != lane)
                {
                    continue;
                }
                if (!TryGetClickJudgeTime(click.Ticks, now, 0f, judgeWindow, out var clickSec))
                {
                    continue;
                }
                var myDiff = MathF.Abs(clickSec - judgeTiming);
                var otherLane = isPrimary ? click.NeighborLane : click.Lane;
                var isOtherWanting = TryGetLaneCandidateDiff(otherLane, clickSec, out var otherDiff);
                if (isOtherWanting)
                {
                    // 另一列是手指所在列时，它在差不多的时间内就优先；否则另一列要明显更近才让给它
                    var isOtherBetter = isPrimary ? otherDiff + LANE_CLICK_PRIMARY_BIAS_SEC < myDiff
                                                  : otherDiff <= myDiff + LANE_CLICK_PRIMARY_BIAS_SEC;
                    if (isOtherBetter && !HasOtherUnusedLaneClick(otherLane, i))
                    {
                        continue;
                    }
                }
                var rank = (isPrimary ? 0 : 2) + (isOtherWanting ? 1 : 0);
                if (rank < bestRank)
                {
                    bestRank = rank;
                    bestIndex = i;
                    bestSec = clickSec;
                    if (rank == 0)
                    {
                        break;
                    }
                }
            }
            if (bestIndex == -1)
            {
                return false;
            }
            _laneInput.UseClick(bestIndex);
            judgeSec = bestSec;
            return true;
        }
        /// <summary>
        /// 下落式地雷 Tap / 地雷星星头：只认本列、判定线附近的新按下。不吃扫键，不看相邻列，也不受垂直判定影响
        /// </summary>
        /// <param name="lane">1~8</param>
        public bool TryUseLaneMineClick(int lane)
        {
            if (!_isLaneMode)
            {
                return false;
            }
            for (var i = 0; i < _laneInput.ClickCount; i++)
            {
                var click = _laneInput.GetClick(i);
                if (click.IsUsed || click.IsSweep || !click.IsInJudgeBand || click.Lane != lane)
                {
                    continue;
                }
                _laneInput.UseClick(i);
                return true;
            }
            return false;
        }
        /// <summary>
        /// 下落式 Slide 保持原样：按标准圆形传感器划分的按住状态（实体传感器也算），与标准游玩的判定相同
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetLaneCircleSensorStatusInThisFrame(SensorArea area)
        {
            var index = (int)area;
            if (index is < 0 or >= 33)
            {
                return SwitchStatus.Off;
            }
            return _isPhysicalSensorOnInThisFrame[index] || _laneInput.CircleSensorHeld[index] ? SwitchStatus.On : SwitchStatus.Off;
        }
        /// <summary>
        /// 下落式点亮手指所在列：触屏手指（按扫键设置）或实体按键按住；自动播放时跟随自动按下的列
        /// </summary>
        /// <param name="lane">1~8</param>
        public bool IsLaneHighlightedInThisFrame(int lane)
        {
            if (USERSETTING_IS_AUTOPLAY)
            {
                return _btnStatusInThisFrame[lane - 1] == SwitchStatus.On;
            }
            return _laneInput.HighlightLanes[lane - 1] || _isPhysicalBtnOnInThisFrame[lane - 1];
        }
        /// <summary>
        /// 下落式地雷 Touch（原版判定）：本帧有手指按进或划进 Touch 本身（不放大的范围），或实体传感器按下
        /// </summary>
        public bool IsLaneMineSensorClickedInThisFrame(SensorArea area)
        {
            var index = (int)area;
            return _isPhysicalSensorClickedInThisFrame[index] || _laneInput.MineSensorClickedCount[index] != 0;
        }
        /// <summary>
        /// 下落式地雷 Touch（原版判定）：有手指按在 Touch 本身上，或实体传感器按住
        /// </summary>
        public bool IsLaneMineSensorOnInThisFrame(SensorArea area)
        {
            var index = (int)area;
            return _isPhysicalSensorOnInThisFrame[index] || _laneInput.MineSensorHeld[index];
        }
        /// <summary>
        /// 下落式 Slide 保持原样：外圈的星星头使用一次圆形传感器点击（手指进入该传感器，或实体传感器按下）
        /// </summary>
        public bool TryUseLaneCircleSensorClick(SensorArea area)
        {
            var index = (int)area;
            if (index is < 0 or >= 33 || _laneCircleUsedCount[index] >= _laneCircleClickedCount[index])
            {
                return false;
            }
            _laneCircleUsedCount[index]++;
            return true;
        }
        /// <summary>
        /// 下落式 Slide（Drag）：判定区对应的任一轨道被按住即视为 On，不需要点击。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetLaneDragStatusInThisFrame(SensorArea area)
        {
            for (var lane = 1; lane <= LaneLayout.LANE_COUNT; lane++)
            {
                if (!LaneLayout.IsSensorInLane(area, lane))
                {
                    continue;
                }
                if (_btnStatusInThisFrame[lane - 1] == SwitchStatus.On)
                {
                    return SwitchStatus.On;
                }
            }
            return SwitchStatus.Off;
        }
        /// <summary>
        /// 下落式 Flick：触屏划动，或实体按键按下（键盘无法划动）
        /// </summary>
        /// <param name="lane">1~8</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsLaneFlickedInThisFrame(int lane)
        {
            if (lane is < 1 or > LaneLayout.LANE_COUNT)
            {
                return false;
            }
            return _laneInput.IsFlicked(lane) || _isPhysicalBtnClickedInThisFrame[lane - 1];
        }
        /// <param name="lane">1~8</param>
        public bool TryUseLaneFlick(int lane)
        {
            if (lane is < 1 or > LaneLayout.LANE_COUNT)
            {
                return false;
            }
            if (_laneInput.TryUseFlick(lane))
            {
                return true;
            }
            var zone = (ButtonZone)(lane - 1);
            return _isPhysicalBtnClickedInThisFrame[lane - 1] && TryUseButtonClickEvent(zone);
        }

        /// <summary>Applies the simulated input prepared during the previous frame.</summary>
        private void AutoplayIOUpdate()
        {
            for (var i = 0; i < InputClickFrame.ButtonCount; i++)
            {
                _btnStatusInPreviousFrame[i] = _btnStatusInThisFrame[i];
                _btnStatusInThisFrame[i] = _btnStatusInNextFrame[i];
                _btnStatusInNextFrame[i] = SwitchStatus.Off;
            }
            for (var i = 0; i < InputClickFrame.SensorCount; i++)
            {
                var sensorState = _sensorStatusInNextFrame[i];
#if !(UNITY_ANDROID || UNITY_IOS)
                if (_isUseButtonRingForTouch && i < InputClickFrame.ButtonCount)
                {
                    sensorState |= _btnStatusInThisFrame[i];
                }
#endif
                _sensorStatusInPreviousFrame[i] = _sensorStatusInThisFrame[i];
                _sensorStatusInThisFrame[i] = sensorState;
                _sensorStatusInNextFrame[i] = SwitchStatus.Off;
            }
        }

        /// <summary>Gets the real or simulated button clicks for the current note update.</summary>
        /// <param name="index">The validated gameplay button index.</param>
        /// <returns>The click timestamps in consumption order.</returns>
        private IReadOnlyList<long> GetButtonClicks(int index)
        {
            if (USERSETTING_IS_AUTOPLAY)
            {
                return GetSimulatedClicks(_btnStatusInPreviousFrame[index], _btnStatusInThisFrame[index]);
            }
            return _inputCleared ? Array.Empty<long>() : _frameClicks.GetButtonClicks(index);
        }

        /// <summary>Gets the real or simulated sensor clicks for the current note update.</summary>
        /// <param name="index">The validated logical sensor index.</param>
        /// <returns>The click timestamps in consumption order.</returns>
        private IReadOnlyList<long> GetSensorClicks(int index)
        {
            if (USERSETTING_IS_AUTOPLAY)
            {
                return GetSimulatedClicks(_sensorStatusInPreviousFrame[index], _sensorStatusInThisFrame[index]);
            }
            if (_isLaneMode)
            {
                return _laneSensorClicks[index];
            }
            return _inputCleared ? Array.Empty<long>() : _frameClicks.GetSensorClicks(index);
        }

        /// <summary>Represents a simulated press edge as a single undated click.</summary>
        /// <param name="previous">The simulated state in the previous frame.</param>
        /// <param name="current">The simulated state in this frame.</param>
        /// <returns>The simulated click or an empty sequence.</returns>
        private static IReadOnlyList<long> GetSimulatedClicks(SwitchStatus previous, SwitchStatus current)
        {
            return previous == SwitchStatus.Off && current == SwitchStatus.On ? s_simulatedClick : Array.Empty<long>();
        }

        /// <summary>Checks whether real button clicks may also satisfy a click on the corresponding outer sensor.</summary>
        /// <param name="index">The logical sensor index.</param>
        /// <returns>Whether this sensor can fall back to that button's click cursor.</returns>
        private bool CanUseButtonClicksForSensor(int index)
        {
#if UNITY_ANDROID || UNITY_IOS
            return false;
#else
            return !USERSETTING_IS_AUTOPLAY && _isUseButtonRingForTouch && index < InputClickFrame.ButtonCount &&
                   _sensorStatusInPreviousFrame[index] == SwitchStatus.Off;
#endif
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsCurrentNoteJudgeable(in TapQueueInfo queueInfo)
        {
            var keyIndex = queueInfo.KeyIndex - 1;
            if (!keyIndex.InRange(0, 7))
            {
                return false;
            }

            var currentIndex = _noteCurrentIndex[keyIndex];
            var index = queueInfo.Index;

            return index <= currentIndex;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsCurrentNoteJudgeable(in TouchQueueInfo queueInfo)
        {
            var sensorPos = queueInfo.SensorPos;
            if (sensorPos > SensorArea.E8 || sensorPos < SensorArea.A1)
            {
                return false;
            }
            var pos = (int)sensorPos;
            var index = queueInfo.Index;
            var currentIndex = _touchCurrentIndex[pos];

            return index <= currentIndex;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void NextNote(in TapQueueInfo queueInfo)
        {
            var keyIndex = queueInfo.KeyIndex - 1;
            if (!keyIndex.InRange(0, 7))
            {
                return;
            }
            ref var currentIndex = ref _noteCurrentIndex[keyIndex];

            currentIndex++;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void NextTouch(in TouchQueueInfo queueInfo)
        {
            var sensorPos = queueInfo.SensorPos;
            if (sensorPos > SensorArea.E8 || sensorPos < SensorArea.A1)
            {
                return;
            }
            var pos = (int)sensorPos;
            ref var currentIndex = ref _touchCurrentIndex[pos];

            currentIndex++;
        }
        /// <summary>Consumes one button click from the current frame.</summary>
        /// <param name="zone">The requested button.</param>
        /// <returns>Whether a click was consumed.</returns>
        public bool TryUseButtonClickEvent(ButtonZone? zone) => TryConsumeButtonClick(zone, out _);

        /// <summary>Consumes the next button click that can be judged in the given window.</summary>
        /// <param name="zone">The requested button.</param>
        /// <param name="fallbackSec">The current frame's chart time.</param>
        /// <param name="musicSec">The consumed click's chart time, or the frame time if unavailable.</param>
        /// <param name="judgeWindow">The allowed time range for a mapped click.</param>
        /// <returns>Whether a click in the window or a fallback click was consumed.</returns>
        public bool TryUseButtonClickEvent(ButtonZone? zone, float fallbackSec, out float musicSec, Range<float>? judgeWindow = null)
        {
            while (TryConsumeButtonClick(zone, out var ticks))
            {
                if (TryGetClickJudgeTime(ticks, fallbackSec, 0f, judgeWindow, out musicSec))
                {
                    return true;
                }
            }
            musicSec = fallbackSec;
            return false;
        }

        /// <summary>Consumes one button click and retrieves its input-clock timestamp.</summary>
        /// <param name="zone">The requested button.</param>
        /// <param name="ticks">The click timestamp, or zero when unavailable.</param>
        /// <returns>Whether a click was consumed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool TryConsumeButtonClick(ButtonZone? zone, out long ticks)
        {
            ticks = 0;
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return false;
            }
            if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return false;
            }

            var index = (int)zone;
            return TryConsumeClick(GetButtonClicks(index), ref _buttonClickCursors[index], out ticks);
        }

        /// <summary>Consumes one sensor click from the current frame.</summary>
        /// <param name="area">The requested sensor.</param>
        /// <returns>Whether a click was consumed.</returns>
        public bool TryUseSensorClickEvent(SensorArea? area) => TryConsumeSensorClick(area, out _);

        /// <summary>Consumes the next sensor click that can be judged in the given window.</summary>
        /// <param name="area">The requested sensor.</param>
        /// <param name="fallbackSec">The current frame's chart time.</param>
        /// <param name="musicSec">The mapped or fallback time after applying the input delay.</param>
        /// <param name="inputOffsetSec">The input delay to subtract from the chart time.</param>
        /// <param name="judgeWindow">The allowed time range for a mapped click.</param>
        /// <returns>Whether a click in the window or a fallback click was consumed.</returns>
        public bool TryUseSensorClickEvent(SensorArea? area, float fallbackSec, out float musicSec,
                                          float inputOffsetSec = 0f, Range<float>? judgeWindow = null)
        {
            while (TryConsumeSensorClick(area, out var ticks))
            {
                if (TryGetClickJudgeTime(ticks, fallbackSec, inputOffsetSec, judgeWindow, out musicSec))
                {
                    return true;
                }
            }
            musicSec = fallbackSec - inputOffsetSec;
            return false;
        }

        /// <summary>Consumes one sensor click and retrieves its input-clock timestamp.</summary>
        /// <param name="area">The requested sensor.</param>
        /// <param name="ticks">The click timestamp, or zero when unavailable.</param>
        /// <returns>Whether a click was consumed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool TryConsumeSensorClick(SensorArea? area, out long ticks)
        {
            ticks = 0;
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return false;
            }
            if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return false;
            }

            var index = (int)area;
            if (TryConsumeClick(GetSensorClicks(index), ref _sensorClickCursors[index], out ticks))
            {
                return true;
            }
            return CanUseButtonClicksForSensor(index) &&
                   TryConsumeClick(GetButtonClicks(index), ref _buttonClickCursors[index], out ticks);
        }

        /// <summary>Consumes the next available click without changing the published input.</summary>
        /// <param name="clicks">The ordered timestamps for the zone.</param>
        /// <param name="cursor">The index of the next unconsumed timestamp.</param>
        /// <param name="ticks">The timestamp of the click, or zero when unavailable.</param>
        /// <returns>Whether a click was consumed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryConsumeClick(IReadOnlyList<long> clicks, ref int cursor, out long ticks)
        {
            if (cursor >= clicks.Count)
            {
                ticks = 0;
                return false;
            }
            ticks = clicks[cursor];
            cursor++;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CheckSensorStatusInThisFrame(SensorArea? area, SwitchStatus targetState)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }

            return _sensorStatusInThisFrame[(int)area] == targetState;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CheckButtonStatusInThisFrame(ButtonZone? zone, SwitchStatus targetState)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            return _btnStatusInThisFrame[(int)zone] == targetState;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CheckButtonStatusInPreviousFrame(ButtonZone? zone, SwitchStatus targetState)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            return _btnStatusInPreviousFrame[(int)zone] == targetState;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CheckSensorStatusInPreviousFrame(SensorArea? area, SwitchStatus targetState)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }

            return _sensorStatusInPreviousFrame[(int)area] == targetState;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetButtonStatusInThisFrame(ButtonZone? zone)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            return _btnStatusInThisFrame[(int)zone];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetButtonStatusInPreviousFrame(ButtonZone? zone)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            return _btnStatusInPreviousFrame[(int)zone];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetSensorStatusInThisFrame(SensorArea? area)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }

            return _sensorStatusInThisFrame[(int)area];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SwitchStatus GetSensorStatusInPreviousFrame(SensorArea? area)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }

            return _sensorStatusInPreviousFrame[(int)area];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsButtonClickedInThisFrame(ButtonZone? zone)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }
            return GetButtonClicks((int)zone).Count != 0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsSensorClickedInThisFrame(SensorArea? area)
        {
            if(area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }
            var index = (int)area;
            return GetSensorClicks(index).Count != 0 ||
                   (CanUseButtonClicksForSensor(index) && GetButtonClicks(index).Count != 0);
        }

        public bool SimulateSensorPress(SensorArea? area)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }
            var i = (int)area;
            var raw = _sensorStatusInNextFrame[i];
            _sensorStatusInNextFrame[i] = SwitchStatus.On;

            return raw == SwitchStatus.Off;
        }
        public bool SimulateButtonPress(ButtonZone? zone)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            var i = (int)zone;
            var raw = _btnStatusInNextFrame[i];
            _btnStatusInNextFrame[i] = SwitchStatus.On;

            return raw == SwitchStatus.Off;
        }
        public bool SimulateSensorClick(SensorArea? area)
        {
            if (area is null)
            {
                MajDebug.LogWarning(SENSOR_IS_NULL);
                return default;
            }
            else if (area < SensorArea.A1 || area > SensorArea.E8)
            {
                MajDebug.LogWarning(SENSOR_OUT_OF_RANGE);
                return default;
            }

            var i = (int)area;
            var raw = _sensorStatusInThisFrame[i] == SwitchStatus.Off &&
                      _sensorStatusInNextFrame[i] == SwitchStatus.Off;
            _sensorStatusInNextFrame[i] = SwitchStatus.On;

            return raw;
        }
        public bool SimulateButtonClick(ButtonZone? zone)
        {
            if (zone is null)
            {
                MajDebug.LogWarning(BUTTON_IS_NULL);
                return default;
            }
            else if (zone < ButtonZone.A1 || zone > ButtonZone.A8)
            {
                MajDebug.LogWarning(BUTTON_OUT_OF_RANGE);
                return default;
            }

            var i = (int)zone;
            var raw = _btnStatusInThisFrame[i] == SwitchStatus.Off &&
                      _btnStatusInNextFrame[i] == SwitchStatus.Off;
            _btnStatusInNextFrame[i] = SwitchStatus.On;

            return raw;
        }
        
    }
}
