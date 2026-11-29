using MajdataPlay.Diagnostics;
using System;
using TMPro;
using UnityEngine;
#nullable enable
namespace MajdataPlay
{
    /// <summary>
    /// The light page drawn instead of the classic scene transition while the touch interface is in use: the page color of the
    /// touch pages, the transition's loading text and, during long waits, a loading bar.
    /// </summary>
    /// <remarks>
    /// <see cref="SceneSwitcher"/> creates the cover the first time a transition uses it and turns it on or off for each
    /// transition (see <see cref="SceneTransitionStyle"/>). The cover is kept across scenes; its opacity follows the transition
    /// progress (<see cref="SceneTransitionStyle.GetCoverAlpha"/>), and it never takes touches.
    /// </remarks>
    internal sealed class LightTransitionCover : MonoBehaviour
    {
        /// <summary>The order in the Debug sorting layer: above the transition, below the chart loading screen (100).</summary>
        private const int CameraSortingOrder = 90;

        /// <summary>The order of the fallback overlay canvas: below the touch pages (30), which fade over the cover.</summary>
        private const int OverlaySortingOrder = 25;

        /// <summary>How long the transition stays fully closed before the loading bar appears.</summary>
        private const float BarDelaySeconds = 0.5f;

        /// <summary>How long the loading bar takes to fade in or out.</summary>
        private const float BarFadeSeconds = 0.3f;

        /// <summary>The progress from which the transition counts as fully closed.</summary>
        private const float ClosedProgress = 0.999f;

        /// <summary>The cover in use, or <see langword="null"/> before the first light transition.</summary>
        private static LightTransitionCover? s_instance;

        /// <summary>Whether the current transition uses the cover.</summary>
        private bool _isActive;

        /// <summary>The canvas of the cover, disabled while the cover is transparent.</summary>
        private Canvas _canvas = null!;

        /// <summary>The canvas group that carries the opacity of the cover.</summary>
        private CanvasGroup _group = null!;

        /// <summary>The full-screen root of the canvas.</summary>
        private RectTransform _root = null!;

        /// <summary>The layer the camera draws, or -1 for an overlay canvas.</summary>
        private int _layer = -1;

        /// <summary>The copy of the transition's loading text.</summary>
        private TextMeshProUGUI _loadingText = null!;

        /// <summary>The canvas group that fades the loading bar.</summary>
        private CanvasGroup _barGroup = null!;

        /// <summary>The track of the loading bar.</summary>
        private RectTransform _barTrack = null!;

        /// <summary>The segment that moves back and forth in the track.</summary>
        private RectTransform _barSegment = null!;

        /// <summary>How long the transition has been fully closed.</summary>
        private float _closedSeconds;

        /// <summary>The time that drives the loading bar.</summary>
        private float _barTime;

        /// <summary>
        /// Turns the cover on for a light transition or off for a classic one; the cover is created the first time it is turned on.
        /// </summary>
        /// <param name="isActive"><see langword="true"/> when the current transition uses the cover.</param>
        public static void SetActive(bool isActive)
        {
            if (s_instance == null)
            {
                if (!isActive)
                {
                    return;
                }
                s_instance = Create();
                if (s_instance == null)
                {
                    return;
                }
            }
            s_instance._isActive = isActive;
            s_instance.Refresh();
        }

        /// <summary>Creates the cover, kept across scenes.</summary>
        /// <returns>The cover, or <see langword="null"/> when it could not be created.</returns>
        private static LightTransitionCover? Create()
        {
            var obj = new GameObject(nameof(LightTransitionCover));
            try
            {
                DontDestroyOnLoad(obj);
                var cover = obj.AddComponent<LightTransitionCover>();
                cover.Build();
                return cover;
            }
            catch (Exception e)
            {
                MajDebug.LogError(nameof(LightTransitionCover), $"Failed to create the light transition cover:\n{e}");
                Destroy(obj);
                return null;
            }
        }

        /// <summary>Builds the page: background, loading text and loading bar.</summary>
        private void Build()
        {
            _root = LightUi.CreateTransitionCanvas(transform, "LightTransitionCanvas", CameraSortingOrder, OverlaySortingOrder,
                                                   out _canvas, out _group, out _layer);
            _canvas.enabled = false;
            var background = LightUi.CreateImage(_root, LightUi.PAGE, 0f);
            background.gameObject.name = "Background";
            LightUi.Stretch(background.rectTransform);
            // 背景铺满全屏，文字与加载条放在安全区域内
            var content = SafeAreaFitter.Create(_root);
            content.gameObject.name = "Content";

            var ui = new LightUi(LightUi.FindFont());
            _loadingText = ui.CreateText(content, string.Empty, 20f, LightUi.MUTED, TextAlignmentOptions.Bottom, FontStyles.Normal);
            _loadingText.enableWordWrapping = true;
            var textRect = _loadingText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(1f, 0f);
            textRect.pivot = new Vector2(0.5f, 0f);
            textRect.offsetMin = new Vector2(80f, 140f);
            textRect.offsetMax = new Vector2(-80f, 224f);

            var bar = LightUi.CreateRect("LoadingBar", content);
            bar.anchorMin = new Vector2(0.5f, 0f);
            bar.anchorMax = new Vector2(0.5f, 0f);
            bar.pivot = new Vector2(0.5f, 0.5f);
            bar.anchoredPosition = new Vector2(0f, 110f);
            bar.sizeDelta = new Vector2(480f, 6f);
            _barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            _barGroup.alpha = 0f;
            _barGroup.blocksRaycasts = false;
            _barGroup.interactable = false;
            var track = LightUi.CreateImage(bar, LightUi.LINE, 3f);
            _barTrack = track.rectTransform;
            LightUi.Stretch(_barTrack);
            var segment = LightUi.CreateImage(_barTrack, LightUi.ACCENT, 3f);
            _barSegment = segment.rectTransform;
            _barSegment.anchorMin = new Vector2(0f, 0f);
            _barSegment.anchorMax = new Vector2(0f, 1f);
            _barSegment.pivot = new Vector2(0f, 0.5f);
            _barSegment.sizeDelta = new Vector2(480f * 0.28f, 0f);
            LightUi.ApplyLayer(transform, _layer);
        }

        private void LateUpdate()
        {
            Refresh();
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        /// <summary>
        /// Updates the opacity from the transition progress, and the loading text and bar while the cover is visible.
        /// </summary>
        private void Refresh()
        {
            var progress = SceneSwitcher.TransitionProgress;
            var alpha = _isActive ? SceneTransitionStyle.GetCoverAlpha(progress, SceneTransitionStyle.IsTouchPageOpen) : 0f;
            var isVisible = alpha > 0f;
            if (_canvas.enabled != isVisible)
            {
                _canvas.enabled = isVisible;
            }
            if (!isVisible)
            {
                _closedSeconds = 0f;
                _barGroup.alpha = 0f;
                return;
            }
            _group.alpha = alpha;
            UpdateLoadingText();
            UpdateLoadingBar(progress);
            // 文字换行或回退字体时会新建子对象，同样要放到摄像机会画的 layer 上
            LightUi.ApplyLayer(_root, _layer);
        }

        /// <summary>Copies the transition's loading text, in a color readable on the light page.</summary>
        private void UpdateLoadingText()
        {
            var switcher = MajInstances.SceneSwitcher;
            var text = switcher != null ? switcher.LoadingText : string.Empty;
            if (_loadingText.text != text)
            {
                _loadingText.text = text;
            }
            var color = LightUi.GetLoadingTextColor(switcher != null ? switcher.LoadingTextColor : Color.white);
            if (_loadingText.color != color)
            {
                _loadingText.color = color;
            }
        }

        /// <summary>
        /// Shows the indeterminate loading bar once the transition has stayed closed for a while, such as while charts are
        /// refreshed or imported, and moves its segment back and forth.
        /// </summary>
        /// <param name="progress">The transition progress.</param>
        private void UpdateLoadingBar(float progress)
        {
            var deltaTime = Time.unscaledDeltaTime;
            _closedSeconds = progress >= ClosedProgress ? _closedSeconds + deltaTime : 0f;
            var target = _closedSeconds > BarDelaySeconds ? 1f : 0f;
            _barGroup.alpha = Mathf.MoveTowards(_barGroup.alpha, target, deltaTime / BarFadeSeconds);
            if (_barGroup.alpha <= 0f)
            {
                return;
            }
            _barTime += deltaTime;
            var trackWidth = _barTrack.rect.width;
            var segmentWidth = trackWidth * 0.28f;
            var t = (Mathf.Sin(_barTime * 2.4f) + 1f) * 0.5f;
            _barSegment.sizeDelta = new Vector2(segmentWidth, _barSegment.sizeDelta.y);
            _barSegment.anchoredPosition = new Vector2(t * (trackWidth - segmentWidth), 0f);
        }
    }
}
