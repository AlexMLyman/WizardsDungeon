using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The HUD, drawn as pixel art: everything but the text goes into one low-resolution texture (one HUD pixel is a
/// whole number of screen pixels, 3 at 1080p) shown over the whole screen, so bars, the heart and the sprite icons
/// share one chunky grid. Nothing sits on a plate: every icon and bar has a black pixel outline so it reads over
/// bright bricks and the dark floor alike.
/// Bottom left: a heart and the health bar, with armor as a thin bar on top of it (no label, like Half-Life). A hit
/// leaves a pale chunk that drains away. Bottom right: the mana bar, glinting when it's full and the special is
/// ready, and over it the potions carried, a stack against the right edge: the first picked up rightmost, the
/// next to be thrown (the last picked up) leftmost, the empty slots as faint bottles to their left. Top left: coins (the only number)
/// and keys. Top middle: a short message when something that matters is picked up (Pickup's HUD Message).
/// Text is TextMeshPro in Alagard, white with a black outline.
/// First version, in the Arena only (2026-12-23); the old HUD objects listed in Hide are switched off there.
/// </summary>
public class PixelHUD : MonoBehaviour
{
    [Tooltip("Roughly how many HUD pixels tall the screen is: a HUD pixel is the whole number of screen pixels that comes closest (3 on a screen about 860 tall, 4 at 1080p).")]
    [SerializeField] private int pixelsTall = 270;
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("Font size in HUD pixels (Alagard is drawn for 16).")]
    [SerializeField] private float textSize = 17f;
    [Tooltip("How dark the soft halo behind the text and potions is right next to them (0 none, 1 black).")]
    [SerializeField, Range(0f, 1f)] private float backdrop = 0.55f;
    [Tooltip("How many HUD pixels out from the shapes the halo takes to fade away.")]
    [SerializeField, Min(1)] private int backdropFade = 7;
    [Tooltip("How big the potions' bottles are drawn: 1 is the sprite's own size. Between whole numbers some of its pixels come out a HUD pixel wider than others.")]
    [SerializeField, Min(1f)] private float potionScale = 1.5f;
    [Header("Readiness bar (Alex, 2026-12-31)")]
    [Tooltip("A small bar under the weapon that fills as it gets ready to fire again, and flashes when it's ready.")]
    [SerializeField] private bool readinessBar = true;
    [SerializeField, Min(4)] private int readyWidth = 40;
    [SerializeField, Min(1)] private int readyHeight = 3;
    [Tooltip("HUD pixels right of the middle of the screen.")]
    [SerializeField] private int readyOffsetX = 0;
    [Tooltip("HUD pixels up from the bottom of the screen.")]
    [SerializeField, Min(1)] private int readyFromBottom = 5;
    [SerializeField] private Sprite coinIcon;
    [SerializeField] private Sprite keyIcon;
    [Tooltip("The metal key, for prison gates.")]
    [SerializeField] private Sprite metalKeyIcon;
    [Tooltip("The old HUD's pieces, switched off while this one is on.")]
    [SerializeField] private GameObject[] hide;

    private static readonly Color32 Black = new(8, 8, 10, 255), Clear = new(0, 0, 0, 0);
    private static readonly Color32 Pale = new(255, 236, 220, 255);
    private struct Ramp { public Color32 light, mid, dark, trough; }
    private static readonly Ramp RedRamp = new() { light = new(255, 120, 110, 255), mid = new(204, 36, 44, 255), dark = new(120, 16, 28, 255), trough = new(92, 26, 34, 255) };
    private static readonly Ramp BlueRamp = new() { light = new(150, 190, 255, 255), mid = new(56, 110, 226, 255), dark = new(28, 56, 150, 255), trough = new(30, 44, 104, 255) };
    // The readiness bar's steel: the armor's ramp at about half brightness.
    private static readonly Ramp QuietSteelRamp = new() { light = new(120, 126, 136, 255), mid = new(84, 92, 106, 255), dark = new(56, 62, 74, 255), trough = new(30, 33, 40, 255) };
    private static readonly Ramp SteelRamp = new() { light = new(230, 238, 246, 255), mid = new(150, 168, 190, 255), dark = new(88, 100, 120, 255), trough = new(64, 72, 86, 255) };

    private static PixelHUD _instance;
    private PlayerStats _stats;
    private PotionBag _bag;
    private FirstPersonController _player;
    private Weapon _readyWeapon;
    private float _readyLast = 1f, _readyAt = -10f;

    private float _scale;
    private int _w, _h;
    private Texture2D _texture;
    private Color32[] _px;
    private bool[] _mark;      // pixels the next halo grows out from
    private bool _marking;
    private int[] _dist;

    // A halo, worked out once and kept until what it surrounds changes (Key: a hash of that group's contents).
    private class HaloLayer { public bool valid; public int key, x0, y0, rw, rh; public byte[] a; }
    private readonly HaloLayer _potionHalo = new(), _coinHalo = new(), _messageHalo = new();
    private RawImage _image;
    private RectTransform _canvas;
    private Canvas _canvasComp;
    private TMP_Text _coins, _message;
    private float _messageAt = -100f;
    private const float MessageIn = 0.2f, MessageHold = 2.6f, MessageOut = 0.5f;

    private float _lostHealth, _lostFrom, _lastHealth = -1f;   // the pale chunk a hit leaves
    private float _lastHit;
    private readonly Dictionary<Sprite, (Color32[] px, int w, int h)> _icons = new();

    /// <summary>Shows a short line at the top of the screen.</summary>
    public static void Message(string text)
    {
        if (_instance == null || _instance._message == null) return;
        _instance._message.text = text;
        _instance._messageAt = Time.unscaledTime;
    }

    private void Awake()
    {
        _instance = this;
        var canvasGo = new GameObject("Pixel HUD", typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        var canvas = _canvasComp = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1;
        _canvas = (RectTransform)canvasGo.transform;
        _image = new GameObject("Pixels", typeof(RawImage)).GetComponent<RawImage>();
        _image.transform.SetParent(_canvas, false);
        _image.raycastTarget = false;
        _coins = MakeText("Coins", TextAlignmentOptions.TopLeft, new Color32(255, 226, 120, 255));
        _message = MakeText("Message", TextAlignmentOptions.Top, Color.white);
        _message.text = "";
    }

    // Tuning Backdrop or Backdrop Fade in the Inspector redoes the kept halos.
    private void OnValidate() { _potionHalo.valid = _coinHalo.valid = _messageHalo.valid = _itemHalo.valid = false; _scaled?.Clear(); }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_texture != null) Destroy(_texture);
    }

    private TMP_Text MakeText(string name, TextAlignmentOptions align, Color color)
    {
        var t = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(_canvas, false);
        if (font != null) t.font = font;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        // Bold and heavily outlined, with a black drop below, so it reads over bright bricks and dark floor alike.
        var m = t.fontMaterial;
        m.EnableKeyword("OUTLINE_ON");
        m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f);
        t.outlineColor = Black;
        t.outlineWidth = 0.45f;
        m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        m.SetColor(ShaderUtilities.ID_UnderlayColor, Color.black);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
        m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.6f);
        var r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        return t;
    }

    private void Fit()
    {
        // The overlay canvas is exactly the view, in screen pixels (no Canvas Scaler on it).
        Vector2 view = _canvas.rect.size;
        float sw = Mathf.Max(1f, view.x), sh = Mathf.Max(1f, view.y);
        // A whole number of screen pixels per HUD pixel keeps every pixel the same size; rounding moves the HUD's share of
        // the screen by at most about 10% on ordinary screens (720p to 4K). Only a tiny window, where the whole number
        // would be 1, scales by the exact fraction instead, so the HUD doesn't shrink there.
        float exact = sh / Mathf.Max(1, pixelsTall);
        float scale = exact < 1.5f ? exact : Mathf.Round(exact);
        int w = Mathf.CeilToInt(sw / scale), h = Mathf.CeilToInt(sh / scale);
        if (_texture != null && Mathf.Approximately(scale, _scale) && w == _w && h == _h) return;
        _scale = scale; _w = w; _h = h;
        if (_texture != null) Destroy(_texture);
        _texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        _px = new Color32[w * h];
        _mark = new bool[w * h];
        _potionHalo.valid = _coinHalo.valid = _messageHalo.valid = false;
        _image.texture = _texture;
        var r = _image.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(w * scale, h * scale);
        _coins.fontSize = _message.fontSize = textSize * scale;
    }

    private void LateUpdate()
    {
        if (_stats == null) _stats = FindAnyObjectByType<PlayerStats>();
        if (_bag == null) _bag = FindAnyObjectByType<PotionBag>();
        // The old HUD's own scripts switch some of its pieces back on, so keep them off.
        foreach (var go in hide) if (go != null && go.activeSelf) go.SetActive(false);
        _canvasComp.enabled = !PauseManager.IsPaused;   // the pause menu draws at the same order, so get out of its way
        if (PauseManager.IsPaused) return;
        Fit();
        System.Array.Clear(_px, 0, _px.Length);
        if (_stats != null)
        {
            HealthAndArmor();
            Mana();
            CoinsAndKeys();
            Readiness();
        }
        Potions();
        MessageLine();
        _texture.SetPixels32(_px);
        _texture.Apply(false);
    }

    // ---- The parts ----

    private void HealthAndArmor()
    {
        float health = _stats.Health / Mathf.Max(1f, _stats.MaxHealth);
        if (_lastHealth < 0f) _lastHealth = health;
        if (health < _lastHealth - 0.0001f)
        {
            _lostFrom = Mathf.Max(_lostFrom, _lastHealth);
            _lastHit = Time.unscaledTime;
        }
        _lastHealth = health;
        // The chunk holds a moment, then drains down to the health that's left.
        if (Time.unscaledTime - _lastHit > 0.45f) _lostFrom = Mathf.MoveTowards(_lostFrom, health, Time.unscaledDeltaTime * 0.8f);
        if (_lostFrom < health) _lostFrom = health;

        const int x = 20, w = HealthW, hh = BarH;   // bigger (Alex, 2026-12-31; was 104 x 9)
        int y = _h - 6 - hh;
        Heart(5, y + (hh - 10) / 2);
        Bar(x, y, w, hh, health, _lostFrom - health, RedRamp, false);
        float armor = _stats.Armor / Mathf.Max(1f, _stats.MaxArmor);
        Bar(x, y - 5, w, 3, armor, 0f, SteelRamp, false);
    }

    private void Mana()
    {
        float mana = _stats.Mana / Mathf.Max(1f, _stats.MaxMana);
        const int w = ManaW, hh = BarH;   // as long as the heart and health bar together (was 112 x 9)
        // Not enough mana for a special: the empty part blinks three times (Alex, 2027-01-01).
        float since = Time.unscaledTime - _stats.SpecialRefusedAt;
        bool blink = since < RefuseBlinkTime && ((int)(since / (RefuseBlinkTime / 6f)) & 1) == 0;
        Bar(_w - 6 - w, _h - 6 - hh, w, hh, mana, 0f, BlueRamp, mana >= 0.999f, true, blink);
    }

    private const float RefuseBlinkTime = 0.6f;
    private const int HealthW = 122, ManaW = 137, BarH = 11;   // two shorter (Alex, 2026-12-31)

    // A small bar under the weapon: fills as the weapon in hand gets ready to fire again, flashes white when it is.
    // The book's bar is its charge. Weapons that fire faster than about 0.2 s stay full (the starting staff).
    private void Readiness()
    {
        if (!readinessBar) return;
        if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();
        if (_player == null || _player.Weapons == null || _player.Weapons.Count == 0) return;
        int index = _player.CurrentWeaponIndex;
        if (index < 0 || index >= _player.Weapons.Count) return;
        var weapon = _player.Weapons[index];
        if (weapon == null) return;
        float ready = weapon is MachineGun gun ? gun.Charge / Mathf.Max(1f, gun.MaxCharge)
            : weapon.FireInterval < 0.2f ? 1f : weapon.CooldownProgress;
        ready = Mathf.Clamp01(ready);
        if (weapon != _readyWeapon) { _readyWeapon = weapon; _readyLast = ready; }
        if (ready >= 0.999f && _readyLast < 0.999f) _readyAt = Time.unscaledTime;
        _readyLast = ready;

        int w = readyWidth, h = readyHeight;
        int x = _w / 2 - w / 2 + readyOffsetX, y = _h - readyFromBottom - h;
        // Styled like the armor bar (Alex, 2026-12-31), but dimmer and with no shine, so it stays quiet (Alex: "too
        // conspicuous"); it flashes white when it becomes ready.
        Bar(x, y, w, h, ready, 0f, QuietSteelRamp, false, false);
        float flash = Mathf.Clamp01(1f - (Time.unscaledTime - _readyAt) / 0.3f);
        if (ready >= 0.999f && flash > 0f)
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    Put(x + i, y + j, Mix(QuietSteelRamp.light, Color.white, flash * 0.6f));
    }

    private void Potions()
    {
        if (_bag == null) return;
        var list = new List<PotionBag.Kind>();
        if (_bag.Infinite) { if (_bag.Next != null) list.Add(_bag.Next); }
        else foreach (var k in _bag.Stack) list.Add(k);
        // A stack against the right edge: the first potion picked up is rightmost, each one after goes on its left,
        // and the leftmost is the one thrown next. The slots still empty are faint bottles to their left, so it's
        // plain how many more there's room for.
        if (!_bag.Infinite) for (int i = list.Count; i < _bag.MaxCarried; i++) list.Insert(0, null);
        var slot = Scaled(Icon(_bag.SlotIcon));
        var icons = new List<(Color32[] px, int w, int h)>();
        int width = 0;
        foreach (var k in list)
        {
            var icon = k == null ? slot : Scaled(Icon(k.icon));
            icons.Add(icon);
            if (icon.px != null) width += icon.w + PotionGap;
        }
        int bottom = _h - 6 - BarH - 6;
        int x = _w - 6 - Mathf.Max(0, width - PotionGap), left = x, top = bottom;
        int key = list.Count;
        foreach (var k in list) key = key * 31 + (k == null ? 0 : k.name.GetHashCode());
        bool fresh = !_potionHalo.valid || _potionHalo.key != key;
        _marking = fresh;
        for (int i = 0; i < list.Count; i++)
        {
            var icon = icons[i];
            if (icon.px == null) continue;
            top = Mathf.Min(top, bottom - icon.h);
            if (list[i] == null) Ghost(icon, x, bottom - icon.h);
            else Blit(icon, x, bottom - icon.h, true, 1f);
            x += icon.w + PotionGap;
        }
        _marking = false;
        if (fresh) BuildHalo(_potionHalo, key, left, top - 1, _w - 6, bottom + 1);
        ApplyHalo(_potionHalo, 1f);
    }

    private const int PotionGap = 3;

    // An icon drawn potionScale times bigger, each of its pixels a block.
    private readonly Dictionary<Color32[], (Color32[] px, int w, int h)> _scaled = new();
    private (Color32[] px, int w, int h) Scaled((Color32[] px, int w, int h) icon)
    {
        float k = Mathf.Max(1f, potionScale);
        if (icon.px == null || k == 1f) return icon;
        int w = Mathf.RoundToInt(icon.w * k), h = Mathf.RoundToInt(icon.h * k);
        if (_scaled.TryGetValue(icon.px, out var cached) && cached.w == w && cached.h == h) return cached;
        var px = new Color32[w * h];
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            px[j * w + i] = icon.px[Mathf.Min(icon.h - 1, (int)(j / k)) * icon.w + Mathf.Min(icon.w - 1, (int)(i / k))];
        return _scaled[icon.px] = (px, w, h);
    }

    private void CoinsAndKeys()
    {
        var coin = Icon(coinIcon);
        int x = 6;
        int haloKey = (_stats.Score * 397 + _stats.KeyCount(KeyKind.Gold)) * 31 + _stats.KeyCount(KeyKind.Metal);
        bool fresh = !_coinHalo.valid || _coinHalo.key != haloKey;
        _marking = fresh;
        if (coin.px != null) { Blit(coin, x, 7, true, 1f); x += coin.w + 4; }
        string count = _stats.Score.ToString();
        if (_coins.text != count) _coins.text = count;
        _coins.rectTransform.anchoredPosition = new Vector2(x * _scale, -4 * _scale);
        _coins.rectTransform.sizeDelta = new Vector2(200 * _scale, 24 * _scale);
        if (fresh) MarkText(_coins);
        x += Mathf.CeilToInt(_coins.preferredWidth / _scale) + 8;
        // Keys on their own row under the coins, one icon each, gold first (Alex, 2026-12-31, mockup C).
        int kx = 6, right = x;
        foreach (var (icon, held) in new[] { (Icon(keyIcon), _stats.KeyCount(KeyKind.Gold)), (Icon(metalKeyIcon), _stats.KeyCount(KeyKind.Metal)) })
            if (icon.px != null)
                for (int i = 0; i < held; i++) { Blit(icon, kx, KeyRowY, true, 1f); kx += icon.w + 2; }
        _marking = false;
        if (fresh) BuildHalo(_coinHalo, haloKey, 0, 0, Mathf.Max(right, kx), kx > 6 ? KeyRowY + 14 : 28);
        ApplyHalo(_coinHalo, 1f);
        SpecialItem();
    }

    private const int KeyRowY = 24;

    // The special item, alone in the top right corner.
    private readonly HaloLayer _itemHalo = new();
    private void SpecialItem()
    {
        var icon = Icon(_stats.SpecialItem);
        if (icon.px == null) return;
        int x = _w - 6 - icon.w, y = 4;
        int key = _stats.SpecialItem.GetHashCode() * 31 + _w;
        bool fresh = !_itemHalo.valid || _itemHalo.key != key;
        _marking = fresh;
        Blit(icon, x, y, true, 1f);
        _marking = false;
        if (fresh) BuildHalo(_itemHalo, key, x - 2, 0, _w - 1, y + icon.h + 2);
        ApplyHalo(_itemHalo, 1f);
    }

    private void MessageLine()
    {
        float t = Time.unscaledTime - _messageAt;
        bool on = t < MessageIn + MessageHold + MessageOut;
        _message.enabled = on;
        if (!on) return;
        float drop = Mathf.Clamp01(t / MessageIn);
        drop = 1f - (1f - drop) * (1f - drop);
        float alpha = t > MessageIn + MessageHold ? 1f - (t - MessageIn - MessageHold) / MessageOut : 1f;
        var r = _message.rectTransform;
        r.sizeDelta = new Vector2(_w * _scale, 24 * _scale);
        int top = Mathf.RoundToInt(Mathf.Lerp(-2f, 10f, drop));
        r.anchoredPosition = new Vector2(0f, top * -_scale);
        _message.alpha = alpha;
        // Redone only while it drops in (a dozen times or so); held and fading, it's the same halo, just fainter.
        int key = _message.text.GetHashCode() * 31 + top;
        if (!_messageHalo.valid || _messageHalo.key != key)
        {
            MarkText(_message);
            BuildHalo(_messageHalo, key, 0, top, _w - 1, top + 24);
        }
        ApplyHalo(_messageHalo, alpha);
    }

    // ---- Drawing (x right, y down from the top left, in HUD pixels) ----

    private void Put(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= _w || y >= _h) return;
        _px[(_h - 1 - y) * _w + x] = c;
        if (_marking) _mark[(_h - 1 - y) * _w + x] = true;
    }

    private void Fill(int x, int y, int w, int h, Color32 c)
    {
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Put(x + i, y + j, c);
    }

    private void Frame(int x, int y, int w, int h, Color32 c)
    {
        Fill(x, y, w, 1, c); Fill(x, y + h - 1, w, 1, c); Fill(x, y, 1, h, c); Fill(x + w - 1, y, 1, h, c);
    }

    private static Color32 Darken(Color32 c, float k) => new((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
    private static Color32 Mix(Color32 a, Color32 b, float k) => Color32.Lerp(a, b, k);

    // A bar as pixel art: a black outline with its corners cut, a trough with a dither in it, and the fill shaded in
    // rows (lit top, a dithered step down to the shadow at the bottom) ending in a slanted, lit edge. Lost: a pale
    // chunk after the fill. Ready: a glint sweeping along it and the outline lit in its color.
    private void Bar(int x, int y, int w, int h, float frac, float lost, Ramp ramp, bool ready, bool shine = true, bool blinkEmpty = false)
    {
        // A blink lights up the empty part (the trough, halfway to the ramp's light), so it reads as "this much is missing".
        if (blinkEmpty) ramp.trough = Mix(ramp.trough, ramp.light, 0.55f);
        Color32 rim = ready ? (Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f ? ramp.light : ramp.mid) : Black;
        Fill(x - 1, y - 2, w + 2, 1, rim); Fill(x - 1, y + h + 1, w + 2, 1, rim);
        Fill(x - 2, y - 1, 1, h + 2, rim); Fill(x + w + 1, y - 1, 1, h + 2, rim);
        Fill(x - 1, y - 1, w + 2, h + 2, Black);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                Put(x + i, y + j, j == 0 ? Mix(ramp.trough, Black, 0.6f) : (j >= h / 2 && ((i + j) & 1) == 0) ? Mix(ramp.trough, Black, 0.45f) : ramp.trough);

        int fill = Mathf.RoundToInt(w * Mathf.Clamp01(frac));
        int pale = Mathf.RoundToInt(w * Mathf.Clamp01(frac + lost)) - fill;
        for (int j = 0; j < h; j++)
        {
            int end = fill;   // square, like the box around it
            for (int i = 0; i < end; i++)
            {
                Color32 c;
                if (j == 0) c = ramp.light;
                else if (h > 3 && j == 1) c = ((i & 1) == 0) ? ramp.light : ramp.mid;
                else if (j == h - 1) c = ramp.dark;
                else if (h > 3 && j == h - 2) c = ((i + j) & 1) == 0 ? ramp.dark : ramp.mid;
                else c = ramp.mid;
                Put(x + i, y + j, c);
            }
            if (end > 0) Put(x + end - 1, y + j, ramp.light);
            for (int i = Mathf.Max(0, end); i < end + pale && i < w; i++) Put(x + i, y + j, ((i + j) & 1) == 0 || j < h / 2 ? Pale : ramp.trough);
        }
        if (shine && fill > 3) { Put(x + 1, y + 1, Color.white); Put(x + 2, y + 1, Color.white); }   // a shine at the start

        if (ready)
        {
            int g = Mathf.RoundToInt(Mathf.Repeat(Time.unscaledTime * 90f, w + 40f)) - 20;
            for (int j = 0; j < h; j++)
                for (int k = 0; k < 3; k++) { int gx = g + k - j; if (gx >= 0 && gx < w) Put(x + gx, y + j, k == 1 ? (Color32)Color.white : ramp.light); }
        }
    }

    private static readonly string[] HeartShape =
    {
        ".###...###.",
        "#woo#.#oox#",
        "#ooxx#xxxx#",
        "#oxxxxxxxx#",
        "#xxxxxxxxx#",
        ".#xxxxxxx#.",
        "..#xxxxx#..",
        "...#xxx#...",
        "....#x#....",
        ".....#.....",
    };

    private void Heart(int x, int y)
    {
        var r = RedRamp;
        bool low = _stats.Health <= _stats.MaxHealth * 0.25f && Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f;
        for (int j = 0; j < HeartShape.Length; j++)
            for (int i = 0; i < HeartShape[j].Length; i++)
            {
                char c = HeartShape[j][i];
                if (c == '.') continue;
                Color32 col = c == '#' ? Black
                    : c == 'w' ? (Color32)Color.white
                    : c == 'o' ? (low ? (Color32)Color.white : new Color32(255, 150, 140, 255))
                    : j >= 7 ? new Color32(176, 24, 36, 255) : new Color32(250, 46, 56, 255);
                Put(x + i, y + j, col);
            }
    }

    // Copies a sprite's pixels in, with a one-pixel black outline round it if asked, dimmed by bright < 1.
    private void Blit((Color32[] px, int w, int h) icon, int x, int y, bool outline, float bright)
    {
        if (outline)
            for (int j = 0; j < icon.h; j++)
                for (int i = 0; i < icon.w; i++)
                {
                    if (icon.px[(icon.h - 1 - j) * icon.w + i].a == 0) continue;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) Put(x + i + dx, y + j + dy, Black);
                }
        for (int j = 0; j < icon.h; j++)
            for (int i = 0; i < icon.w; i++)
            {
                var c = icon.px[(icon.h - 1 - j) * icon.w + i];
                if (c.a == 0) continue;
                Put(x + i, y + j, bright < 1f ? Mix(Black, c, bright) : c);
            }
    }

    // Marks the box of each letter of a text, for a halo to grow out from: text isn't drawn on the pixel grid.
    private void MarkText(TMP_Text t)
    {
        if (t.havePropertiesChanged) t.ForceMeshUpdate();
        var info = t.textInfo;
        Vector2 at = t.rectTransform.anchoredPosition;   // anchored and pivoted at the top left
        for (int i = 0; i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible) continue;
            int x0 = Mathf.FloorToInt((at.x + c.bottomLeft.x) / _scale), x1 = Mathf.CeilToInt((at.x + c.topRight.x) / _scale);
            int y0 = Mathf.FloorToInt(-(at.y + c.topRight.y) / _scale), y1 = Mathf.CeilToInt(-(at.y + c.bottomLeft.y) / _scale);
            for (int y = Mathf.Max(0, y0); y <= y1 && y < _h; y++)
                for (int x = Mathf.Max(0, x0); x <= x1 && x < _w; x++) _mark[(_h - 1 - y) * _w + x] = true;
        }
    }

    // Works out a translucent black halo hugging whatever was marked inside the box: darkest right against the
    // shapes and fading out over Backdrop Fade pixels, so it follows each bottle, coin and word, never reading as a
    // box. Distances are a two-pass chamfer (3 straight, 4 diagonal), so about a pixel's accuracy. Kept in the layer.
    private void BuildHalo(HaloLayer layer, int key, int x0, int y0, int x1, int y1)
    {
        int fade = backdropFade;
        x0 = Mathf.Max(0, x0 - fade); y0 = Mathf.Max(0, y0 - fade);
        x1 = Mathf.Min(_w - 1, x1 + fade); y1 = Mathf.Min(_h - 1, y1 + fade);
        int rw = x1 - x0 + 1, rh = y1 - y0 + 1;
        layer.valid = true; layer.key = key; layer.x0 = x0; layer.y0 = y0; layer.rw = Mathf.Max(0, rw); layer.rh = Mathf.Max(0, rh);
        if (rw <= 0 || rh <= 0) return;
        if (layer.a == null || layer.a.Length < rw * rh) layer.a = new byte[rw * rh];
        if (_dist == null || _dist.Length < rw * rh) _dist = new int[rw * rh];
        const int Far = 1 << 20;
        for (int j = 0; j < rh; j++)
            for (int i = 0; i < rw; i++)
                _dist[j * rw + i] = _mark[(_h - 1 - (y0 + j)) * _w + x0 + i] ? 0 : Far;
        for (int j = 0; j < rh; j++)
            for (int i = 0; i < rw; i++)
            {
                int k = j * rw + i, d = _dist[k];
                if (i > 0) d = Mathf.Min(d, _dist[k - 1] + 3);
                if (j > 0)
                {
                    d = Mathf.Min(d, _dist[k - rw] + 3);
                    if (i > 0) d = Mathf.Min(d, _dist[k - rw - 1] + 4);
                    if (i < rw - 1) d = Mathf.Min(d, _dist[k - rw + 1] + 4);
                }
                _dist[k] = d;
            }
        for (int j = rh - 1; j >= 0; j--)
            for (int i = rw - 1; i >= 0; i--)
            {
                int k = j * rw + i, d = _dist[k];
                if (i < rw - 1) d = Mathf.Min(d, _dist[k + 1] + 3);
                if (j < rh - 1)
                {
                    d = Mathf.Min(d, _dist[k + rw] + 3);
                    if (i < rw - 1) d = Mathf.Min(d, _dist[k + rw + 1] + 4);
                    if (i > 0) d = Mathf.Min(d, _dist[k + rw - 1] + 4);
                }
                _dist[k] = d;
            }
        for (int j = 0; j < rh; j++)
            for (int i = 0; i < rw; i++)
            {
                _mark[(_h - 1 - (y0 + j)) * _w + x0 + i] = false;
                float t = Mathf.Max(0f, 1f - _dist[j * rw + i] / 3f / fade);
                layer.a[j * rw + i] = (byte)(255f * backdrop * t * t * (3f - 2f * t));
            }
    }

    // Lays a kept halo in under what's drawn: it only fills pixels nothing has been drawn on.
    private void ApplyHalo(HaloLayer layer, float strength)
    {
        if (!layer.valid) return;
        for (int j = 0; j < layer.rh; j++)
        {
            int row = (_h - 1 - (layer.y0 + j)) * _w + layer.x0;
            for (int i = 0; i < layer.rw; i++)
            {
                byte a = (byte)(layer.a[j * layer.rw + i] * strength);
                if (a == 0) continue;
                int p = row + i;
                if (_px[p].a < a) _px[p] = new Color32(0, 0, 0, a);
            }
        }
    }

    // An empty slot: the bottle's shape in dim gray, its edge a little lighter, outlined in black like the rest.
    private void Ghost((Color32[] px, int w, int h) icon, int x, int y)
    {
        bool On(int i, int j) => i >= 0 && j >= 0 && i < icon.w && j < icon.h && icon.px[(icon.h - 1 - j) * icon.w + i].a != 0;
        for (int j = 0; j < icon.h; j++)
            for (int i = 0; i < icon.w; i++)
            {
                if (!On(i, j)) continue;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) Put(x + i + dx, y + j + dy, Black);
            }
        for (int j = 0; j < icon.h; j++)
            for (int i = 0; i < icon.w; i++)
            {
                if (!On(i, j)) continue;
                bool edge = !On(i - 1, j) || !On(i + 1, j) || !On(i, j - 1) || !On(i, j + 1);
                Put(x + i, y + j, edge ? new Color32(84, 84, 96, 255) : new Color32(34, 34, 42, 255));
            }
    }

    // A sprite's own pixels, trimmed to what's drawn. Its texture isn't readable, so it's copied through the GPU once.
    private (Color32[] px, int w, int h) Icon(Sprite s)
    {
        if (s == null) return (null, 0, 0);
        if (_icons.TryGetValue(s, out var cached)) return cached;
        var tex = s.texture;
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var r = s.textureRect;
        var copy = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var all = copy.GetPixels32();
        int w = copy.width, h = copy.height;
        Destroy(copy);
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            if (all[j * w + i].a > 0) { minX = Mathf.Min(minX, i); maxX = Mathf.Max(maxX, i); minY = Mathf.Min(minY, j); maxY = Mathf.Max(maxY, j); }
        if (maxX < 0) return _icons[s] = (null, 0, 0);
        int tw = maxX - minX + 1, th = maxY - minY + 1;
        var px = new Color32[tw * th];
        for (int j = 0; j < th; j++) for (int i = 0; i < tw; i++)
        {
            var c = all[(minY + j) * w + minX + i];
            px[j * tw + i] = c.a > 127 ? new Color32(c.r, c.g, c.b, 255) : Clear;
        }
        return _icons[s] = (px, tw, th);
    }
}
