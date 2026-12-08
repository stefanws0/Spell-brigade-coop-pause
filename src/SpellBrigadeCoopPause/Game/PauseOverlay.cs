namespace SpellBrigadeCoopPause.Game;

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// The mod's own screen-space canvas: a dark veil over the game while paused, "PAUSED" with who paused and how to
/// resume, then the big 3-2-1 and a short "GO!". Text uses the font most of the game's own text uses (found the same
/// way as the Minimap's counters), else TextMeshPro's default font.
/// </summary>
internal static class PauseOverlay
{
    private const int UiLayer = 5;
    private const int SortingOrder = 30000; // above the HUD; the game's own menus still work underneath
    private const float FontRetrySeconds = 2f;

    private static readonly Color VeilColor = new(0f, 0f, 0f, 0.55f);
    private static readonly Color TextColor = new(0.99f, 0.97f, 0.81f, 1f);

    private static readonly Color BannerColor = new(0.05f, 0.06f, 0.11f, 0.88f);
    private static readonly Color BannerLineColor = new(0.86f, 0.70f, 0.36f, 1f);

    private static GameObject? _root;
    private static Image? _veil;
    private static GameObject? _banner;
    private static bool? _bannerLaidOut;

    /// <summary>True while the banner look is on screen (for the self-test).</summary>
    public static bool BannerShown => _banner != null && _banner.activeInHierarchy;
    private static TextMeshProUGUI? _big;
    private static TextMeshProUGUI? _small;
    private static TMP_FontAsset? _font;
    private static float _nextFontTry;
    private const float PunchSeconds = 0.25f;
    private static float _punchAt = -10f;
    private static string _shownBig = "";
    private static string _shownSmall = "";

    public static void Hide()
    {
        if (_root != null && _root.activeSelf) _root.SetActive(false);
    }

    /// <param name="big">Main line ("PAUSED", "3", "GO!").</param>
    /// <param name="small">Second line, or empty.</param>
    /// <param name="veil">Darken the game behind the text.</param>
    /// <param name="accent">Colour for the main line (the pausing player's colour), or null.</param>
    public static void Show(string big, string small, bool veil, Color? accent, float now)
    {
        if (!Ensure(now)) return;
        if (!_root!.activeSelf) _root.SetActive(true);
        bool banner = ModConfig.Look.Value == OverlayLook.Banner;
        if (_bannerLaidOut != banner) Layout(banner);
        veil &= !banner; // the banner carries the text on its own: the game stays visible above and below it
        if (_veil!.enabled != veil) _veil.enabled = veil;
        if (_shownBig != big)
        {
            _big!.text = big;
            _shownBig = big;
            _punchAt = now; // every new number (and GO!) pops in
        }

        // the pop: 1.35x down to 1x in a quarter second (on the real clock: the game clock stands still)
        float age = now - _punchAt;
        float pop = age >= 0f && age < PunchSeconds ? 1f + 0.35f * Mathf.Pow(1f - age / PunchSeconds, 2f) : 1f;
        _big!.rectTransform.localScale = new Vector3(pop, pop, 1f);

        if (_shownSmall != small)
        {
            _small!.text = small;
            _shownSmall = small;
        }

        _big!.color = accent ?? TextColor;
        if (_font == null && now >= _nextFontTry) TryGameFont(now);
    }

    private static bool Ensure(float now)
    {
        if (_root != null) return true;
        try
        {
            ModLog.Step("PauseOverlay: creating the canvas");
            _root = new GameObject("SpellBrigadeCoopPause");
            _root.layer = UiLayer;
            UObject.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var veilGo = new GameObject("Veil");
            veilGo.layer = UiLayer;
            veilGo.transform.SetParent(_root.transform, false);
            _veil = veilGo.AddComponent<Image>();
            _veil.color = VeilColor;
            _veil.raycastTarget = false; // never block the game's own menus
            Stretch(_veil.rectTransform, Vector2.zero, Vector2.one);

            _banner = new GameObject("Banner");
            _banner.layer = UiLayer;
            _banner.transform.SetParent(_root.transform, false);
            var band = _banner.AddComponent<Image>();
            band.color = BannerColor;
            band.raycastTarget = false;
            Stretch(band.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 0.68f));
            BannerLine("Top", 1f);
            BannerLine("Bottom", 0f);
            _banner.SetActive(false);

            _big = NewText("Big", 160f, new Vector2(0f, 0.45f), new Vector2(1f, 0.75f));
            _small = NewText("Small", 40f, new Vector2(0f, 0.2f), new Vector2(1f, 0.45f));
            TryGameFont(now);
            _root.SetActive(false);
            ModLog.Step("PauseOverlay: canvas created");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("overlay", ex, now, 60f);
            if (_root != null) UObject.Destroy(_root);
            _root = null;
            return false;
        }
    }

    /// <summary>A thin gold line along the banner's top (1) or bottom (0) edge.</summary>
    private static void BannerLine(string name, float edge)
    {
        var go = new GameObject(name);
        go.layer = UiLayer;
        go.transform.SetParent(_banner!.transform, false);
        var img = go.AddComponent<Image>();
        img.color = BannerLineColor;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, edge);
        rt.anchorMax = new Vector2(1f, edge);
        rt.offsetMin = new Vector2(0f, -1.5f);
        rt.offsetMax = new Vector2(0f, 1.5f);
    }

    /// <summary>Plain: text over the game. Banner: both lines sit inside the dark band.</summary>
    private static void Layout(bool banner)
    {
        _bannerLaidOut = banner;
        if (_banner != null && _banner.activeSelf != banner) _banner.SetActive(banner);
        if (banner)
        {
            Stretch(_big!.rectTransform, new Vector2(0f, 0.46f), new Vector2(1f, 0.68f));
            Stretch(_small!.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 0.47f));
        }
        else
        {
            Stretch(_big!.rectTransform, new Vector2(0f, 0.45f), new Vector2(1f, 0.75f));
            Stretch(_small!.rectTransform, new Vector2(0f, 0.2f), new Vector2(1f, 0.45f));
        }
    }

    private static TextMeshProUGUI NewText(string name, float size, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name);
        go.layer = UiLayer;
        go.transform.SetParent(_root!.transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.color = TextColor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = false;
        t.raycastTarget = false;
        t.outlineWidth = 0.15f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        Stretch(t.rectTransform, anchorMin, anchorMax);
        return t;
    }

    private static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>The font most active TextMeshPro texts use right now.</summary>
    private static void TryGameFont(float now)
    {
        _nextFontTry = now + FontRetrySeconds;
        try
        {
            var texts = UObject.FindObjectsOfType<TextMeshProUGUI>();
            var counts = new Dictionary<IntPtr, (TMP_FontAsset font, int n)>();
            foreach (var t in texts)
            {
                if (t == null || !t.isActiveAndEnabled || t == _big || t == _small) continue;
                var f = t.font;
                if (f == null) continue;
                counts.TryGetValue(f.Pointer, out var entry);
                counts[f.Pointer] = (f, entry.n + 1);
            }

            if (counts.Count == 0) return;
            _font = counts.Values.OrderByDescending(e => e.n).First().font;
            if (_big != null) _big.font = _font;
            if (_small != null) _small.font = _font;
            ModLog.Info($"Pause text uses the game's font '{_font.name}'.");
        }
        catch (Exception ex)
        {
            _nextFontTry = now + 30f;
            ModLog.ErrorThrottled("font", ex, now, 60f);
        }
    }
}
