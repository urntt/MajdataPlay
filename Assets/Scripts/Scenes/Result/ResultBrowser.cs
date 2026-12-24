using Cysharp.Threading.Tasks;
using LitMotion;
using MajdataPlay.Collections;
using MajdataPlay.Diagnostics;
using MajdataPlay.IO;
using MajdataPlay.Misc.Base;
using MajdataPlay.Scenes.Game;
using MajdataPlay.Scenes.Game.Notes;
using MajdataPlay.Scenes.List;
using MajdataPlay.Settings;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#nullable enable
namespace MajdataPlay.Scenes.Result
{
    /// <summary>
    /// 新结算界面需要的数据：本次成绩、保存之前的历史最佳，以及已展开的判定表（判定统计是 ref struct，不能保存，先转成文字）
    /// </summary>
    internal sealed class ResultViewData
    {
        public static readonly ScoreNoteType[] NOTE_TYPES = { ScoreNoteType.Tap, ScoreNoteType.Hold, ScoreNoteType.Slide, ScoreNoteType.Touch, ScoreNoteType.Break };
        public static readonly string[] NOTE_TYPE_NAMES = { "TAP", "HOLD", "SLIDE", "TOUCH", "BREAK" };

        public required GameResult Result { get; init; }
        public required bool IsClassic { get; init; }
        public required double Achievement { get; init; }
        public required double HistoryAchievement { get; init; }
        public required long HistoryPlayCount { get; init; }
        /// <summary>
        /// 开启了 Mod，本次成绩不保存
        /// </summary>
        public required bool IsScoreDiscarded { get; init; }
        /// <summary>
        /// 行：TAP、HOLD、SLIDE、TOUCH、BREAK、合计；列：CRITICAL、PERFECT、GREAT、GOOD、MISS
        /// </summary>
        public required string[,] JudgeTable { get; init; }
        public required string AverageOffsetText { get; init; }

        public static ResultViewData Create(GameResult result, bool isClassic, double historyAchievement, long historyPlayCount, bool isScoreDiscarded)
        {
            var table = new string[NOTE_TYPES.Length + 1, 5];
            for (var i = 0; i < NOTE_TYPES.Length; i++)
            {
                var info = JudgeDetail.UnpackJudgeRecord(result.JudgeRecord[NOTE_TYPES[i]]);
                table[i, 0] = info.CriticalPerfect.ToString(CultureInfo.InvariantCulture);
                table[i, 1] = info.Perfect.ToString(CultureInfo.InvariantCulture);
                table[i, 2] = info.Great.ToString(CultureInfo.InvariantCulture);
                table[i, 3] = info.Good.ToString(CultureInfo.InvariantCulture);
                table[i, 4] = info.Miss.ToString(CultureInfo.InvariantCulture);
            }
            // BREAK 的 PERFECT 与原版相同：写成“2550 的个数+2500 的个数”
            var breakRecord = result.JudgeRecord[ScoreNoteType.Break];
            var break2550 = breakRecord[JudgeGrade.FastPerfect2nd] + breakRecord[JudgeGrade.LatePerfect2nd];
            var break2500 = breakRecord[JudgeGrade.FastPerfect3rd] + breakRecord[JudgeGrade.LatePerfect3rd];
            table[NOTE_TYPES.Length - 1, 1] = break2550 + break2500 == 0 ? "0" : $"{break2550}+{break2500}";
            var total = JudgeDetail.UnpackJudgeRecord(result.JudgeRecord.TotalJudgeInfo);
            var totalRow = NOTE_TYPES.Length;
            table[totalRow, 0] = total.CriticalPerfect.ToString(CultureInfo.InvariantCulture);
            table[totalRow, 1] = total.Perfect.ToString(CultureInfo.InvariantCulture);
            table[totalRow, 2] = total.Great.ToString(CultureInfo.InvariantCulture);
            table[totalRow, 3] = total.Good.ToString(CultureInfo.InvariantCulture);
            table[totalRow, 4] = total.Miss.ToString(CultureInfo.InvariantCulture);

            // 平均偏移：单位跟随设置，负数为偏早
            var diffs = result.NoteJudgeDiffs;
            string averageOffset;
            if (MajEnv.UserSettings.Judge.OffsetUnit == OffsetUnitOption.Second)
            {
                averageOffset = diffs.IsEmpty ? "0.000s" : $"{(diffs.ToArray().Average() / 1000f).ToString("F3", CultureInfo.InvariantCulture)}s";
            }
            else
            {
                averageOffset = diffs.IsEmpty ? "0.0f" : $"{(diffs.ToArray().Average() / MajEnv.FRAME_LENGTH_MSEC).ToString("F1", CultureInfo.InvariantCulture)}f";
            }
            return new ResultViewData()
            {
                Result = result,
                IsClassic = isClassic,
                Achievement = isClassic ? result.Acc.Classic : result.Acc.DX,
                HistoryAchievement = historyAchievement,
                HistoryPlayCount = historyPlayCount,
                IsScoreDiscarded = isScoreDiscarded,
                JudgeTable = table,
                AverageOffsetText = averageOffset,
            };
        }
    }

    /// <summary>
    /// 列表式选歌时使用的新结算界面：浅色风格，左栏曲绘与曲目信息、收藏、点赞与上传；右栏达成率、DX 分、判定表与判定分布；
    /// 右下角“继续”。保存、上传、语音与 BGM 仍由 <see cref="ResultScreenManager"/> 负责，原界面停止渲染
    /// </summary>
    internal sealed class ResultBrowser : MonoBehaviour
    {
        const float MARGIN = 48f;
        const float COLUMN_GAP = 40f;
        const float CARD_GAP = 20f;
        const float ROLL_DURATION_SEC = 1.5f;
        const float CONTENT_TOP = 100f;
        /// <summary>
        /// The size of the player nickname and avatar at the top right; the height is also the avatar diameter.
        /// </summary>
        const float PROFILE_WIDTH = 300f;
        const float PROFILE_HEIGHT = 52f;
        /// <summary>
        /// The share of the space under the top bar and above the floating buttons that the cover may take in landscape, so it
        /// does not fill a short screen such as a phone in landscape.
        /// </summary>
        const float COVER_HEIGHT_SHARE = 0.6f;
        const float TOAST_DURATION_SEC = 2.4f;
        /// <summary>
        /// The size of the recording status above the icon buttons at the bottom right, and its distance from them.
        /// </summary>
        const float RECORDING_STATUS_WIDTH = 360f;
        const float RECORDING_STATUS_HEIGHT = 44f;
        const float RECORDING_STATUS_GAP = 14f;

        ResultScreenManager _manager = null!;
        ResultViewData _data = null!;
        LightUi _ui = null!;
        /// <summary>
        /// The full-screen root of the canvas: the page background and the modal dimming.
        /// </summary>
        RectTransform _canvasRoot = null!;
        /// <summary>
        /// The safe-area child of the canvas that holds the page content, see <see cref="LightUi.CreateSafeRoot"/>.
        /// </summary>
        RectTransform _root = null!;
        CanvasGroup _group = null!;
        readonly SceneCanvasHider _canvasHider = new();
        RectTransform _content = null!;
        RectTransform _viewport = null!;
        Vector2 _lastSize = Vector2.zero;

        TextMeshProUGUI? _achievementText;
        Image? _coverImage;
        Image? _heart;
        /// <summary>
        /// The feedback icon button, hidden until the chart is known to accept feedback.
        /// </summary>
        Button _feedbackButton = null!;
        /// <summary>
        /// The icon of <see cref="_feedbackButton"/>.
        /// </summary>
        Image _feedbackIcon = null!;
        /// <summary>
        /// The holder of <see cref="_feedbackButton"/> and its shadow, hidden while the chart does not accept feedback.
        /// </summary>
        RectTransform _feedbackHolder = null!;
        /// <summary>
        /// Whether the modal shows the feedback dialog, so taps on the dimming do not close it while a request may be running.
        /// </summary>
        bool _isFeedbackDialogShown;
        Button? _uploadButton;
        TextMeshProUGUI? _uploadStatus;
        Button _continueButton = null!;
        /// <summary>
        /// The icon of <see cref="_continueButton"/>.
        /// </summary>
        Image _continueIcon = null!;
        Button _retryButton = null!;
        /// <summary>
        /// The icon of <see cref="_retryButton"/>.
        /// </summary>
        Image _retryIcon = null!;
        /// <summary>
        /// The icon buttons at the bottom right in their order from the right edge, with their icons.
        /// </summary>
        readonly List<(RectTransform Holder, Image Icon)> _actionButtons = new(4);
        /// <summary>
        /// The current size of the icon buttons at the bottom right.
        /// </summary>
        float _actionButtonSize = LightUi.ACTION_BUTTON_SIZE;
        /// <summary>
        /// The current distance of the icon buttons from the bottom of the safe area.
        /// </summary>
        float _actionButtonBottom = MARGIN;
        /// <summary>
        /// The recording status above the icon buttons: it tells why Continue is still faded while the recording is saved, and
        /// whether the recording was saved. Hidden when nothing was recorded.
        /// </summary>
        RectTransform _recordingStatus = null!;
        /// <summary>
        /// The text of <see cref="_recordingStatus"/>.
        /// </summary>
        TextMeshProUGUI _recordingStatusText = null!;
        RectTransform _modal = null!;
        RectTransform _toast = null!;
        TextMeshProUGUI _toastText = null!;
        float _toastRemaining = 0f;
        bool _isWaitingShare = false;
        bool _isHidden = false;
        Vector2Int _graphSize;
        Texture? _graphTexture;
        Sprite? _cover;
        MotionHandle _rollMotion;
        bool _hasRolled = false;
        bool _isLeaving = false;

        /// <summary>
        /// Gets whether the touch result page is on screen: from its creation until it is destroyed or the classic result page is
        /// switched to.
        /// </summary>
        public static bool IsOpen { get; private set; } = false;

        /// <summary>
        /// Gets whether the results of a game are shown on the touch result page rather than the classic one.
        /// </summary>
        /// <param name="mode">The mode of the game: dan and practice results keep the classic page.</param>
        /// <param name="style">The selected song list style; the touch result page belongs to the touch interface.</param>
        /// <returns><see langword="true"/> when the touch result page is used.</returns>
        public static bool IsUsedFor(GameMode mode, ListStyleOption style)
        {
            return style == ListStyleOption.List && mode == GameMode.Normal;
        }

        public static ResultBrowser? Create(ResultScreenManager manager, ResultViewData data)
        {
            try
            {
                var obj = new GameObject("ResultBrowser");
                var browser = obj.AddComponent<ResultBrowser>();
                browser.Init(manager, data);
                return browser;
            }
            catch (Exception e)
            {
                MajDebug.LogError(e);
                IsOpen = false;
                InputManager.SuppressTouchPanelSimulation = false;
                return null;
            }
        }

        #region Lifecycle
        void Init(ResultScreenManager manager, ResultViewData data)
        {
            _manager = manager;
            _data = data;
            _ui = new LightUi(LightUi.FindFont());
            LightUi.EnsureEventSystem();
            _canvasRoot = LightUi.CreateOverlayCanvas(transform, "ResultBrowserCanvas", 30, out _group);
            LightUi.FollowTransition(_group, false);
            // 背景铺满全屏，内容放在安全区域内（避开刘海、圆角与底部横条）
            _root = LightUi.CreateSafeRoot(_canvasRoot, LightUi.PAGE);
            _content = LightUi.CreateScroll(_root, 0f, 0f, 0f, 0f, out var scroll);
            _viewport = (RectTransform)_content.parent;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            BuildRecordingStatus();
            BuildActionButtons();

            // 左上角：临时切回原版结算界面（只对这一次结算生效）
            var classicButton = _ui.CreateButton(_root, "MAJTEXT_RESULT_CLASSIC".i18n(), LightUi.PAPER, LightUi.TEXT, 19f, SwitchToClassic, 12f);
            LightUi.PlaceTopLeft((RectTransform)classicButton.transform, MARGIN, 24f, 170f, 52f);
            // 右上角：玩家昵称与头像
            var profile = _ui.CreatePlayerProfile(_root, PROFILE_HEIGHT, LightUi.PAGE);
            LightUi.PlaceTopRight(profile, MARGIN, 24f, PROFILE_WIDTH, PROFILE_HEIGHT);
            BuildModal();
            BuildToast();

            _canvasHider.Hide(gameObject);
            IsOpen = true;
            // 屏幕触摸不再模拟机台按键（否则点按钮会同时触发 A4 退出、A5 收藏等）；实体按键照常可用
            InputManager.SuppressTouchPanelSimulation = true;
            LoadCoverAsync().Forget();
        }
        /// <summary>
        /// Builds the recording status above the icon buttons, hidden until there is something to show;
        /// <see cref="PlaceActionButtons"/> places it.
        /// </summary>
        void BuildRecordingStatus()
        {
            var background = LightUi.CreateImage(_root, LightUi.PAPER, 12f);
            _recordingStatus = background.rectTransform;
            _recordingStatusText = _ui.CreateText(_recordingStatus, string.Empty, 17f, LightUi.MUTED, TextAlignmentOptions.Center, FontStyles.Normal);
            LightUi.Stretch(_recordingStatusText.rectTransform, 8f);
            _recordingStatus.gameObject.SetActive(false);
        }
        /// <summary>
        /// Shows the current recording status of the result screen; the text changes at most once per second.
        /// </summary>
        void UpdateRecordingStatus()
        {
            var status = _manager.RecordingStatus;
            if (_recordingStatusText.text == status)
            {
                return;
            }
            _recordingStatusText.text = status;
            _recordingStatusText.color = _manager.IsRecordingSaveFailed ? LightUi.RED : LightUi.MUTED;
            _recordingStatus.gameObject.SetActive(status.Length > 0);
        }
        /// <summary>
        /// Builds the icon buttons at the bottom right, from right to left: Continue, Play Again, Share and Feedback. Feedback is
        /// last so that hiding it leaves no gap; it is shown once the chart is known to accept feedback, which needs a reply from the
        /// server. Continue, Play Again and Feedback stay faded until the score is saved and uploaded.
        /// </summary>
        void BuildActionButtons()
        {
            _actionButtons.Clear();
            _continueButton = CreateActionButton(UiSprites.ArrowRight, LightUi.ACCENT, Color.white, 0.2f, Continue, out _continueIcon);
            _retryButton = CreateActionButton(UiSprites.Retry, LightUi.PAPER, LightUi.TEXT, 0.16f, Retry, out _retryIcon);
            CreateActionButton(UiSprites.Share, LightUi.PAPER, LightUi.TEXT, 0.16f, ShowShareModal, out _);
            _feedbackButton = CreateActionButton(UiSprites.Comment, LightUi.PAPER, LightUi.FAVORITE, 0.16f, () => ShowFeedbackDialog(false), out _feedbackIcon);
            _feedbackHolder = _actionButtons[_actionButtons.Count - 1].Holder;
            _feedbackHolder.gameObject.SetActive(_manager.IsFeedbackAvailable);
            PlaceActionButtons(_root.rect.height);
        }
        /// <summary>
        /// Creates the next icon button at the bottom right, to the left of the ones created before; <see cref="PlaceActionButtons"/>
        /// places and sizes it.
        /// </summary>
        /// <param name="icon">The icon sprite.</param>
        /// <param name="fill">The background color.</param>
        /// <param name="iconColor">The icon color.</param>
        /// <param name="shadowOpacity">The opacity of the shadow.</param>
        /// <param name="onClick">The action run when the button is tapped.</param>
        /// <param name="iconImage">The icon image of the button.</param>
        /// <returns>The button.</returns>
        Button CreateActionButton(Sprite icon, Color fill, Color iconColor, float shadowOpacity, UnityAction onClick, out Image iconImage)
        {
            var holder = LightUi.CreateActionButton(_root, icon, fill, iconColor, shadowOpacity, onClick, out var button, out iconImage);
            _actionButtons.Add((holder, iconImage));
            return button;
        }
        /// <summary>
        /// Places the icon buttons from the right edge leftwards, as far from the bottom of the screen as from the right edge; they
        /// are <see cref="LightUi.ACTION_BUTTON_SIZE"/> wide unless the screen is short, see <see cref="LightUi.GetActionButtonSize"/>.
        /// </summary>
        /// <param name="height">The height of the page.</param>
        void PlaceActionButtons(float height)
        {
            _actionButtonSize = LightUi.GetActionButtonSize(height);
            _actionButtonBottom = LightUi.GetActionButtonBottom(_root, MARGIN);
            var gap = LightUi.GetActionButtonGap(_actionButtonSize);
            for (var slot = 0; slot < _actionButtons.Count; slot++)
            {
                var (holder, icon) = _actionButtons[slot];
                LightUi.PlaceActionButton(holder, icon, MARGIN + slot * (_actionButtonSize + gap), _actionButtonBottom, _actionButtonSize);
            }
            _recordingStatus.anchorMin = new Vector2(1f, 0f);
            _recordingStatus.anchorMax = new Vector2(1f, 0f);
            _recordingStatus.pivot = new Vector2(1f, 0f);
            _recordingStatus.sizeDelta = new Vector2(RECORDING_STATUS_WIDTH, RECORDING_STATUS_HEIGHT);
            _recordingStatus.anchoredPosition = new Vector2(-MARGIN, _actionButtonBottom + _actionButtonSize + RECORDING_STATUS_GAP);
        }
        async UniTaskVoid LoadCoverAsync()
        {
            var song = _data.Result.SongDetail;
            try
            {
                var sprite = await song.GetCoverAsync(true, token: this.GetCancellationTokenOnDestroy());
                await UniTask.SwitchToMainThread();
                if (this == null)
                {
                    return;
                }
                _cover = sprite;
                if (_coverImage != null)
                {
                    LightUi.SetCover(_coverImage, sprite);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                MajDebug.LogWarning($"[ResultBrowser] Failed to load cover of {song.Title}: {e.Message}");
            }
        }
        void OnDestroy()
        {
            IsOpen = false;
            InputManager.SuppressTouchPanelSimulation = false;
            _rollMotion.TryCancel();
            if (_graphTexture != null)
            {
                Destroy(_graphTexture);
            }
        }
        void Update()
        {
            if (_isHidden)
            {
                return;
            }
            // 原版评价面板只由机台实体按键（A4、B4/E4）打开，属于原版界面：打开时切回原版，否则会被新界面挡住；触摸用自己的评价窗口
            if (_manager.IsFeedbackShowing)
            {
                SwitchToClassic();
                return;
            }
            LightUi.FollowTransition(_group, _isLeaving || _manager.IsExited);
            UpdateToast();
            // 转场基本打开后再开始滚动达成率
            if (!_hasRolled && SceneSwitcher.TransitionProgress < 0.3f && _achievementText != null)
            {
                _hasRolled = true;
                PlayAchievementRoll();
            }
            UpdateDynamicParts();
        }
        void LateUpdate()
        {
            if (_isHidden)
            {
                return;
            }
            // 屏幕方向或尺寸变化时重新排版
            var size = _viewport.rect.size;
            if (size.x > 0f && size.y > 0f && (size - _lastSize).sqrMagnitude > 1f)
            {
                _lastSize = size;
                Layout(size.x, size.y);
            }
        }
        #endregion

        #region Layout
        void Layout(float width, float height)
        {
            _rollMotion.TryCancel();
            LightUi.ClearChildren(_content);
            PlaceActionButtons(height);
            var isLandscape = width >= height * 1.1f;
            float leftX, leftWidth, rightX, rightWidth, rightTop;
            if (isLandscape)
            {
                // 曲绘边长同时受高度限制，横屏手机等矮屏上不占满整屏高度
                var coverLimit = (height - CONTENT_TOP - LightUi.GetActionButtonClearance(_actionButtonSize, _actionButtonBottom)) * COVER_HEIGHT_SHARE;
                leftWidth = Mathf.Min(Mathf.Clamp(width * 0.3f, 360f, 520f), Mathf.Max(240f, coverLimit));
                leftX = MARGIN;
                rightX = leftX + leftWidth + COLUMN_GAP;
                rightWidth = width - rightX - MARGIN;
                rightTop = CONTENT_TOP;
            }
            else
            {
                leftWidth = Mathf.Min(width - MARGIN * 2f, 520f);
                leftX = (width - leftWidth) * 0.5f;
                rightX = MARGIN;
                rightWidth = width - MARGIN * 2f;
                rightTop = 0f;
            }
            var leftBottom = BuildLeftColumn(leftX, CONTENT_TOP, leftWidth);
            if (!isLandscape)
            {
                rightTop = leftBottom + 32f;
            }
            var rightBottom = BuildRightColumn(rightX, rightTop, rightWidth);
            // 底部给右下角悬浮的图标键留出空间
            _content.sizeDelta = new Vector2(0f, Mathf.Max(leftBottom, rightBottom) + LightUi.GetActionButtonClearance(_actionButtonSize, _actionButtonBottom));
            if (_hasRolled)
            {
                SetAchievementText(_data.Achievement);
            }
        }
        /// <summary>
        /// 左栏：圆角曲绘（右上角爱心）、难度、曲名、曲与谱、点赞与上传、成绩是否保存
        /// </summary>
        float BuildLeftColumn(float x, float y, float width)
        {
            var result = _data.Result;
            var song = result.SongDetail;
            var level = result.Level;
            var cover = LightUi.CreateRoundedCover(_content, 22f, LightUi.PAGE, out var coverFrame);
            LightUi.PlaceTopLeft(coverFrame, x, y, width, width);
            LightUi.SetCover(cover, _cover);
            _coverImage = cover;

            // 爱心收藏：调用原有的收藏组件（A5 也走它），状态以收藏夹为准
            // 圆形底用高分辨率圆形贴图；爱心的视觉重心偏上，下移按钮尺寸的 5%
            var heartBack = LightUi.CreateImage(_content, new Color(1f, 1f, 1f, 0.92f), 0f);
            heartBack.sprite = UiSprites.Circle;
            heartBack.type = Image.Type.Simple;
            heartBack.raycastTarget = true;
            LightUi.PlaceTopLeft(heartBack.rectTransform, x + width - 74f, y + 14f, 60f, 60f);
            var heartButton = heartBack.gameObject.AddComponent<Button>();
            heartButton.targetGraphic = heartBack;
            LightUi.SetButtonColors(heartButton);
            heartButton.onClick.AddListener(ToggleFavorite);
            _heart = LightUi.CreateImage(heartBack.transform, Color.white, 0f);
            _heart.preserveAspect = true;
            var heartRect = _heart.rectTransform;
            heartRect.anchorMin = new Vector2(0.5f, 0.5f);
            heartRect.anchorMax = new Vector2(0.5f, 0.5f);
            heartRect.sizeDelta = new Vector2(36f, 36f);
            heartRect.anchoredPosition = new Vector2(0f, -3f);
            UpdateHeart();

            var cursor = y + width + 20f;
            var levels = song.Levels;
            var levelIndex = (int)level;
            var levelText = levelIndex < levels.Length ? levels[levelIndex] : string.Empty;
            var difficulty = ScoreExchange.GetDifficultyName(level);
            var levelColor = LightUi.GetDifficultyColor(level);
            var tag = LightUi.CreateImage(_content, LightUi.WithAlpha(levelColor, 0.12f), 12f);
            // 难度标签与曲绘同宽
            LightUi.PlaceTopLeft(tag.rectTransform, x, cursor, width, 44f);
            var tagLabel = _ui.CreateText(tag.transform, string.IsNullOrEmpty(levelText) ? difficulty : $"{difficulty} {levelText}", 20f, levelColor, TextAlignmentOptions.Center, FontStyles.Bold);
            LightUi.Stretch(tagLabel.rectTransform, 4f);
            cursor += 56f;

            var title = _ui.CreateText(_content, song.Title, 36f, LightUi.TEXT, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceTopLeft(title.rectTransform, x, cursor, width, 56f);
            title.gameObject.AddComponent<TMPMarqueeText>();
            cursor += 58f;
            var designers = song.Designers;
            var designer = levelIndex < designers.Length && !string.IsNullOrWhiteSpace(designers[levelIndex]) ? designers[levelIndex] : "—";
            var artist = string.IsNullOrWhiteSpace(song.Artist) ? "—" : song.Artist;
            var credits = _ui.CreateText(_content, $"{"MAJTEXT_LIST_LABEL_ARTIST".i18n()} {artist}    {"MAJTEXT_LIST_LABEL_DESIGNER".i18n()} {designer}", 19f, LightUi.MUTED, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            LightUi.PlaceTopLeft(credits.rectTransform, x, cursor, width, 30f);
            cursor += 44f;

            // 分享成绩、评价在右下角的图标键里
            var sender = _manager.OnlineSender;
            _uploadButton = null;
            _uploadStatus = null;

            // 网络谱面：上传成绩
            if (sender != null && sender.CanInteract)
            {
                if (!MajEnv.SystemSettings.IsAnyModActive())
                {
                    _uploadButton = _ui.CreateButton(_content, "MAJTEXT_RESULT_UPLOAD".i18n(), LightUi.PAPER, LightUi.ACCENT, 19f, () => _manager.OnlineSender.RequestUpload());
                    LightUi.PlaceTopLeft((RectTransform)_uploadButton.transform, x, cursor, 150f, 50f);
                    _uploadStatus = _ui.CreateText(_content, string.Empty, 17f, LightUi.MUTED, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
                    LightUi.PlaceTopLeft(_uploadStatus.rectTransform, x + 166f, cursor, width - 166f, 50f);
                    cursor += 62f;
                }
            }
            if (_data.IsScoreDiscarded)
            {
                var notice = _ui.CreateText(_content, "MAJTEXT_RESULT_NOT_SAVED".i18n(), 17f, LightUi.RED, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
                LightUi.PlaceTopLeft(notice.rectTransform, x, cursor, width, 30f);
                cursor += 40f;
            }
            return cursor;
        }
        /// <summary>
        /// 右栏：达成率卡片、DX 分卡片、判定表、FAST/LATE 与平均偏移、判定分布
        /// </summary>
        float BuildRightColumn(float x, float y, float width)
        {
            var result = _data.Result;
            var cursor = y;

            // 达成率：大字（滚动）、评级、FC/AP；下一行与历史最佳比较
            var accCard = CreateCard(x, cursor, width, 168f);
            var topRow = LightUi.CreateRow(accCard, TextAnchor.MiddleLeft, 18f);
            LightUi.PlaceRow(topRow, 32f, 14f, 32f, 96f);
            _achievementText = _ui.AddFittedText(topRow, FormatAchievement(0d), 64f, LightUi.TEXT, FontStyles.Bold);
            var grade = LightUi.GetGrade(result.Acc.DX);
            _ui.AddBadge(topRow, grade, LightUi.GetGradeColor(grade), 28f);
            var combo = LightUi.GetComboText(result.ComboState);
            if (!string.IsNullOrEmpty(combo))
            {
                _ui.AddBadge(topRow, combo, LightUi.GetComboColor(result.ComboState), 26f);
            }
            var compareRow = LightUi.CreateRow(accCard, TextAnchor.MiddleLeft, 12f);
            LightUi.PlaceRow(compareRow, 34f, 114f, 32f, 36f);
            var diff = _data.Achievement - _data.HistoryAchievement;
            var diffText = $"{diff.ToString("+0.0000;-0.0000;0", CultureInfo.InvariantCulture)}%";
            var diffColor = diff > 0 ? LightUi.GREEN : diff < 0 ? LightUi.RED : LightUi.MUTED;
            if (_data.HistoryPlayCount <= 0)
            {
                _ui.AddBadge(compareRow, "MAJTEXT_RESULT_FIRST_PLAY".i18n(), LightUi.ACCENT, 18f);
            }
            else
            {
                _ui.AddFittedText(compareRow, "MAJTEXT_RESULT_VS_BEST".i18n(diffText), 21f, diffColor, FontStyles.Bold);
                if (diff > 0)
                {
                    _ui.AddBadge(compareRow, "MAJTEXT_RESULT_NEW_RECORD".i18n(), LightUi.GOLD, 18f);
                }
            }
            cursor += 168f + CARD_GAP;

            // DX 分与星级、进度条
            var dxCard = CreateCard(x, cursor, width, 116f);
            var dxText = _ui.CreateText(dxCard, $"DX  {result.DXScore.ToString(CultureInfo.InvariantCulture)} / {result.TotalDXScore.ToString(CultureInfo.InvariantCulture)}", 26f, LightUi.TEXT, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceRow(dxText.rectTransform, 32f, 16f, 160f, 40f);
            var stars = LightUi.GetDxStarCount(result.DXScore, result.TotalDXScore);
            if (stars > 0)
            {
                var starText = _ui.CreateText(dxCard, $"✧{stars}", 28f, LightUi.GOLD, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
                LightUi.PlaceRow(starText.rectTransform, 32f, 14f, 32f, 42f);
            }
            LightUi.AddDxProgressBar(dxCard, 32f, 74f, 32f, 12f, result.DXScore, result.TotalDXScore);
            cursor += 116f + CARD_GAP;

            // 判定表
            const float ROW_HEIGHT = 36f;
            var tableHeight = 64f + ROW_HEIGHT * (ResultViewData.NOTE_TYPES.Length + 2);
            var judgeCard = CreateCard(x, cursor, width, tableHeight);
            var judgeTitle = _ui.CreateText(judgeCard, "MAJTEXT_RESULT_JUDGE".i18n(), 19f, LightUi.TEXT, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceRow(judgeTitle.rectTransform, 32f, 14f, 32f, 32f);
            var columnColors = new[] { _manager.critColor, _manager.perfectColor, _manager.greatColor, _manager.goodColor, LightUi.MUTED };
            var columnNames = new[] { "CRITICAL", "PERFECT", "GREAT", "GOOD", "MISS" };
            const float LABEL_WIDTH = 130f;
            var columnWidth = (width - 64f - LABEL_WIDTH) / columnNames.Length;
            var tableTop = 52f;
            for (var c = 0; c < columnNames.Length; c++)
            {
                var header = _ui.CreateText(judgeCard, columnNames[c], 16f, columnColors[c], TextAlignmentOptions.Center, FontStyles.Bold);
                LightUi.PlaceTopLeft(header.rectTransform, 32f + LABEL_WIDTH + c * columnWidth, tableTop, columnWidth, ROW_HEIGHT);
            }
            var rowCount = ResultViewData.NOTE_TYPES.Length + 1;
            for (var r = 0; r < rowCount; r++)
            {
                var rowTop = tableTop + ROW_HEIGHT * (r + 1);
                var isTotal = r == rowCount - 1;
                if (isTotal)
                {
                    var line = LightUi.CreateImage(judgeCard, LightUi.LINE, 0f);
                    LightUi.PlaceRow(line.rectTransform, 32f, rowTop, 32f, 1f);
                }
                var label = isTotal ? "MAJTEXT_RESULT_TOTAL".i18n() : ResultViewData.NOTE_TYPE_NAMES[r];
                var labelText = _ui.CreateText(judgeCard, label, 17f, isTotal ? LightUi.TEXT : LightUi.MUTED, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                LightUi.PlaceTopLeft(labelText.rectTransform, 32f, rowTop, LABEL_WIDTH, ROW_HEIGHT);
                for (var c = 0; c < columnNames.Length; c++)
                {
                    var value = _ui.CreateText(judgeCard, _data.JudgeTable[r, c], 19f, LightUi.TEXT, TextAlignmentOptions.Center, isTotal ? FontStyles.Bold : FontStyles.Normal);
                    LightUi.PlaceTopLeft(value.rectTransform, 32f + LABEL_WIDTH + c * columnWidth, rowTop, columnWidth, ROW_HEIGHT);
                }
            }
            cursor += tableHeight + CARD_GAP;

            // FAST / LATE 与平均偏移；判定分布
            const float BOTTOM_HEIGHT = 210f;
            var statsWidth = Mathf.Floor((width - CARD_GAP) * 0.34f);
            var statsCard = CreateCard(x, cursor, statsWidth, BOTTOM_HEIGHT);
            AddStat(statsCard, "FAST", result.Fast.ToString(CultureInfo.InvariantCulture), LightUi.BLUE, 18f);
            AddStat(statsCard, "LATE", result.Late.ToString(CultureInfo.InvariantCulture), LightUi.RED, 78f);
            AddStat(statsCard, "MAJTEXT_RESULT_AVG_OFFSET".i18n(), _data.AverageOffsetText, LightUi.TEXT, 138f);
            var graphCard = CreateCard(x + statsWidth + CARD_GAP, cursor, width - statsWidth - CARD_GAP, BOTTOM_HEIGHT);
            var graphTitle = _ui.CreateText(graphCard, "MAJTEXT_RESULT_DISTRIBUTION".i18n(), 19f, LightUi.TEXT, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceRow(graphTitle.rectTransform, 28f, 14f, 28f, 32f);
            var graph = LightUi.CreateRect("Graph", graphCard).gameObject.AddComponent<RawImage>();
            graph.raycastTarget = false;
            var graphRect = graph.rectTransform;
            graphRect.anchorMin = Vector2.zero;
            graphRect.anchorMax = Vector2.one;
            graphRect.offsetMin = new Vector2(24f, 18f);
            graphRect.offsetMax = new Vector2(-24f, -56f);
            // 按屏幕上的实际像素尺寸生成，避免放大后出锯齿
            var canvas = _root.GetComponent<Canvas>();
            var pixelScale = canvas != null ? Mathf.Max(1f, canvas.scaleFactor) : 1f;
            var graphWidth = Mathf.Clamp(Mathf.RoundToInt((width - statsWidth - CARD_GAP - 48f) * pixelScale), 64, 4096);
            var graphHeight = Mathf.Clamp(Mathf.RoundToInt((BOTTOM_HEIGHT - 74f) * pixelScale), 32, 2048);
            var graphTexture = GetGraphTexture(graphWidth, graphHeight);
            if (graphTexture != null)
            {
                graph.texture = graphTexture;
            }
            else
            {
                graph.color = new Color(1f, 1f, 1f, 0f);
            }
            cursor += BOTTOM_HEIGHT;
            return cursor;
        }
        RectTransform CreateCard(float x, float y, float width, float height)
        {
            var card = LightUi.CreateImage(_content, LightUi.PAPER, 18f);
            LightUi.PlaceTopLeft(card.rectTransform, x, y, width, height);
            return card.rectTransform;
        }
        void AddStat(RectTransform card, string label, string value, Color valueColor, float top)
        {
            var labelText = _ui.CreateText(card, label, 17f, LightUi.MUTED, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceRow(labelText.rectTransform, 28f, top, 28f, 50f);
            var valueText = _ui.CreateText(card, value, 30f, valueColor, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LightUi.PlaceRow(valueText.rectTransform, 28f, top, 28f, 50f);
        }
        /// <summary>
        /// 判定分布图用原结算界面的绘制方法生成一次，之后重新排版时复用
        /// </summary>
        Texture? GetGraphTexture(int width, int height)
        {
            var size = new Vector2Int(width, height);
            if (_graphTexture != null && _graphSize == size)
            {
                return _graphTexture;
            }
            if (_graphTexture != null)
            {
                Destroy(_graphTexture);
                _graphTexture = null;
            }
            try
            {
                _graphSize = size;
                _graphTexture = _manager.DrawNoteJudgeDiffGraph(_data.Result.NoteJudgeDiffs.Span, height, width);
            }
            catch (Exception e)
            {
                MajDebug.LogError(e);
                _graphTexture = null;
            }
            return _graphTexture;
        }
        #endregion

        #region Dynamic
        void PlayAchievementRoll()
        {
            _rollMotion.TryCancel();
            _rollMotion = LMotion.Create(0d, _data.Achievement, ROLL_DURATION_SEC)
                                 .WithEase(Ease.OutQuart)
                                 .Bind(SetAchievementText);
        }
        void SetAchievementText(double value)
        {
            if (_achievementText != null)
            {
                _achievementText.text = FormatAchievement(value);
            }
        }
        /// <summary>
        /// 与原版相同：截断而不是四舍五入，经典模式两位小数，否则四位
        /// </summary>
        string FormatAchievement(double achievement)
        {
            var precision = _data.IsClassic ? 100d : 10000d;
            var digits = _data.IsClassic ? 2 : 4;
            var truncated = Math.Floor(achievement * precision) / precision;
            return $"{truncated.ToString($"F{digits}", CultureInfo.InvariantCulture)}%";
        }
        /// <summary>
        /// 每帧更新：继续按钮是否可点、收藏状态、评价按钮、上传的状态文字
        /// </summary>
        void UpdateDynamicParts()
        {
            // 能否评价要等服务器回复（评价面板的初始化）后才知道，确定之后再显示评价键
            var isFeedbackAvailable = _manager.IsFeedbackAvailable;
            if (_feedbackHolder.gameObject.activeSelf != isFeedbackAvailable)
            {
                _feedbackHolder.gameObject.SetActive(isFeedbackAvailable);
            }
            LightUi.SetIconButtonInteractable(_feedbackButton, _feedbackIcon, _manager.IsAllTaskFinished);
            // 保存与上传完成之前，继续和再玩一次是淡的、不能点
            var canContinue = _manager.IsAllTaskFinished && _manager.IsInited && !_manager.IsExited && !_isLeaving;
            LightUi.SetIconButtonInteractable(_continueButton, _continueIcon, canContinue);
            LightUi.SetIconButtonInteractable(_retryButton, _retryIcon, canContinue);
            UpdateHeart();
            UpdateRecordingStatus();
            var sender = _manager.OnlineSender;
            if (sender == null)
            {
                return;
            }
            if (_uploadButton != null)
            {
                // 自动上传完成后，只在失败时允许重新上传
                _uploadButton.interactable = !sender.IsScorePosted && _manager.IsAllTaskFinished;
            }
            if (_uploadStatus != null)
            {
                var uploadText = sender.UploadText;
                if (_uploadStatus.text != uploadText)
                {
                    _uploadStatus.text = uploadText;
                }
            }
        }
        void UpdateHeart()
        {
            if (_heart == null)
            {
                return;
            }
            var isFavorite = SongStorage.IsInMyFavorites(_data.Result.SongDetail);
            _heart.sprite = isFavorite ? UiSprites.HeartFilled : UiSprites.HeartOutline;
            _heart.color = isFavorite ? LightUi.FAVORITE : LightUi.MUTED;
        }
        void ToggleFavorite()
        {
            // 走原有的收藏组件，A5 与按钮的状态保持一致
            if (_manager.favoriteAdder != null)
            {
                _manager.favoriteAdder.FavoratePressed();
            }
            UpdateHeart();
        }
        #region Share & classic
        void BuildModal()
        {
            // 遮罩铺满全屏，小窗居中
            _modal = LightUi.CreateRect("Modal", _canvasRoot);
            LightUi.Stretch(_modal);
            var dim = _modal.gameObject.AddComponent<Image>();
            dim.color = new Color(0.09f, 0.125f, 0.2f, 0.4f);
            var dimButton = _modal.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(OnModalDimTapped);
            _modal.gameObject.SetActive(false);
        }
        /// <summary>
        /// 分享本局成绩：与详情页相同的格式选择
        /// </summary>
        void ShowShareModal()
        {
            var formats = new[] { ScoreShareFormatOption.Image, ScoreShareFormatOption.Text, ScoreShareFormatOption.Csv, ScoreShareFormatOption.Json };
            var height = 100f + formats.Length * 64f + 74f;
            // 白色小窗在安全区域内居中，放不下时整体缩小；面板拦截点击，免得冒泡到背后的遮罩把弹窗关掉
            _isFeedbackDialogShown = false;
            var panelRect = LightUi.CreateModalPanel(_modal, _canvasRoot, _root, 480f, height);
            var title = _ui.CreateText(panelRect, "MAJTEXT_LIST_CHOOSE_SHARE".i18n(), 22f, LightUi.TEXT, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LightUi.PlaceRow(title.rectTransform, 28f, 24f, 28f, 38f);
            for (var i = 0; i < formats.Length; i++)
            {
                var format = formats[i];
                var option = _ui.CreateButton(panelRect, $"MAJSETTING_PROPERTY_ShareFormat_OPTION_{format}".i18n(), LightUi.PAGE, LightUi.TEXT, 19f, () =>
                {
                    HideModal();
                    ShareResult(format);
                });
                LightUi.PlaceRow((RectTransform)option.transform, 28f, 86f + i * 64f, 28f, 54f);
            }
            var cancel = _ui.CreateButton(panelRect, "MAJTEXT_LIST_CANCEL".i18n(), LightUi.PAPER, LightUi.MUTED, 18f, HideModal);
            LightUi.PlaceRow((RectTransform)cancel.transform, 28f, height - 74f, 28f, 50f);
        }
        /// <summary>
        /// Opens the touch feedback dialog for the chart of this result.
        /// </summary>
        /// <param name="isPrompt">
        /// Whether the dialog is the first-play prompt of Continue: its left button is Skip, and the results are left once the
        /// feedback is sent or skipped. Otherwise it is opened by the Feedback button and only closes.
        /// </param>
        void ShowFeedbackDialog(bool isPrompt)
        {
            var song = _manager.FeedbackSong;
            if (_isLeaving || song is null)
            {
                return;
            }
            _manager.MarkFeedbackPrompted();
            _isFeedbackDialogShown = true;
            var panel = LightUi.CreateModalPanel(_modal, _canvasRoot, _root, ChartFeedbackDialog.WIDTH, ChartFeedbackDialog.HEIGHT);
            var cancelLabel = (isPrompt ? "MAJTEXT_FEEDBACK_SKIP" : "MAJTEXT_LIST_CANCEL").i18n();
            ChartFeedbackDialog.Show(_ui, panel, song, cancelLabel, isSubmitted => OnFeedbackDialogClosed(isPrompt, isSubmitted));
        }
        /// <summary>
        /// Closes the feedback dialog; the first-play prompt then leaves the results, and a sent feedback is confirmed by a toast
        /// otherwise.
        /// </summary>
        /// <param name="isPrompt">Whether the dialog was the first-play prompt of Continue.</param>
        /// <param name="isSubmitted">Whether the feedback was sent.</param>
        void OnFeedbackDialogClosed(bool isPrompt, bool isSubmitted)
        {
            _isFeedbackDialogShown = false;
            HideModal();
            if (isPrompt)
            {
                Continue();
                return;
            }
            if (isSubmitted)
            {
                ShowToast("MAJTEXT_LIST_FEEDBACK_DONE".i18n());
            }
        }
        /// <summary>
        /// Closes the modal.
        /// </summary>
        void HideModal()
        {
            _isFeedbackDialogShown = false;
            _modal.gameObject.SetActive(false);
        }
        /// <summary>
        /// Closes the modal when its dimming is tapped, except while the feedback dialog is shown: it closes with its own buttons.
        /// </summary>
        void OnModalDimTapped()
        {
            if (_isFeedbackDialogShown)
            {
                return;
            }
            HideModal();
        }
        void ShareResult(ScoreShareFormatOption format)
        {
            var result = _data.Result;
            var song = result.SongDetail;
            // 本局的达成率、评级、FC/AP 与 DX；游玩次数取存档里的值
            var score = MaiScore.CreateFromResult(result, result.Level);
            score.PlayCount = Math.Max(1L, ScoreManager.GetScore(song, result.Level).PlayCount);
            _isWaitingShare = true;
            ScoreExchange.StartShareResult(song, result.Level, score, format);
        }
        void BuildToast()
        {
            var toast = LightUi.CreateImage(_root, LightUi.Hex(0x343F56), 12f);
            _toast = toast.rectTransform;
            _toast.anchorMin = new Vector2(0.5f, 1f);
            _toast.anchorMax = new Vector2(0.5f, 1f);
            _toast.pivot = new Vector2(0.5f, 1f);
            _toast.sizeDelta = new Vector2(440f, 58f);
            _toast.anchoredPosition = new Vector2(0f, -24f);
            _toastText = _ui.CreateText(_toast, string.Empty, 18f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            LightUi.Stretch(_toastText.rectTransform, 10f);
            _toast.gameObject.SetActive(false);
        }
        void UpdateToast()
        {
            if (_isWaitingShare && ScoreExchange.ShareState != ScoreActionState.Running)
            {
                _isWaitingShare = false;
                ShowToast((ScoreExchange.ShareState == ScoreActionState.Done ? "MAJTEXT_LIST_SHARE_DONE" : "MAJTEXT_LIST_SHARE_FAILED").i18n());
            }
            if (_toastRemaining > 0f)
            {
                _toastRemaining -= Time.unscaledDeltaTime;
                if (_toastRemaining <= 0f)
                {
                    _toast.gameObject.SetActive(false);
                }
            }
        }
        /// <summary>
        /// Shows a toast at the top of the safe area for <see cref="TOAST_DURATION_SEC"/>, replacing the one shown.
        /// </summary>
        /// <param name="text">The text of the toast.</param>
        void ShowToast(string text)
        {
            _toastText.text = text;
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
            _toastRemaining = TOAST_DURATION_SEC;
        }
        /// <summary>
        /// 临时切回原版结算界面：隐藏新界面、恢复原画布，屏幕触摸重新模拟机台按键（A4 继续、A5 收藏等）
        /// </summary>
        void SwitchToClassic()
        {
            _isHidden = true;
            IsOpen = false;
            _rollMotion.TryCancel();
            _canvasRoot.gameObject.SetActive(false);
            _canvasHider.Restore();
            InputManager.SuppressTouchPanelSimulation = false;
        }
        #endregion
        /// <summary>
        /// Leaves the results; on the first play of a chart that accepts feedback, the feedback dialog is offered first.
        /// </summary>
        void Continue()
        {
            if (_isLeaving)
            {
                return;
            }
            if (_manager.ShouldPromptFeedback && _manager.FeedbackSong is not null)
            {
                ShowFeedbackDialog(true);
                return;
            }
            if (_manager.TryExit())
            {
                _isLeaving = true;
            }
        }
        /// <summary>
        /// Plays the same chart again: shows the loading screen used by the song list and leaves the result screen.
        /// </summary>
        void Retry()
        {
            if (_isLeaving || !_manager.TryRetry())
            {
                return;
            }
            _isLeaving = true;
            var result = _data.Result;
            ListLoadingScreen.Show(result.SongDetail, result.Level, LightUi.GetDifficultyColor(result.Level), _cover, _ui.Font);
        }
        #endregion
    }
}
