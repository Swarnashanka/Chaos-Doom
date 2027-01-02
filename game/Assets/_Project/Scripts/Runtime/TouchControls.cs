#nullable enable
using System;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// On-screen touch controls for phones and tablets: a floating left stick
    /// for movement with a second FIRE button just above it, drag-anywhere-else
    /// to aim, and a right-hand cluster for fire, jump, jetpack, reload, weapon
    /// swap, Rift Fist melee and the three abilities. The right-hand FIRE
    /// button also acts as a look stick: hold it to shoot and drag that same
    /// thumb to turn the camera, while the left FIRE button lets the right
    /// thumb aim freely. The desktop keyboard/mouse path in
    /// <see cref="MatchBootstrap"/> keeps working next to it.
    ///
    /// Everything is laid out in logical units at a fixed height of 720 and
    /// scaled by <see cref="UiScale"/> so the controls are the same physical
    /// size on a 6-inch phone and a 1080p monitor. Touch positions come from
    /// <see cref="Input.touches"/> and are converted into the same logical
    /// space. The HUD draws in the same logical space in <c>MatchBootstrap</c>.
    /// </summary>
    public sealed class TouchControls
    {
        public const float LogicalHeight = 720f;
        private const float StickZoneWidth = 0.42f;
        private const float StickZoneHeight = 0.80f;

        // Degrees of aim per logical pixel. Logical width is 720 * aspect
        // ratio, so a full-width swipe turns the view roughly 200-350 degrees
        // on any phone regardless of resolution.
        private const float LookDegreesPerUnit = 0.16f;
        private const float DeadZone = 0.08f;

        private sealed class TouchButton
        {
            public string Label = string.Empty;
            public float X;
            public float Y;
            public float R;
            public Color Tint;
            public int Finger = -1;
            public bool Held;
            public bool Pressed;
        }

        private readonly TouchButton _fire = new() { Label = "FIRE", Tint = new Color(1f, 0.42f, 0.16f) };
        private readonly TouchButton _fire2 = new() { Label = "FIRE", Tint = new Color(1f, 0.42f, 0.16f) };
        private readonly TouchButton _jump = new() { Label = "JUMP", Tint = new Color(0.30f, 0.55f, 0.95f) };
        private readonly TouchButton _jet = new() { Label = "JET", Tint = new Color(0.30f, 0.75f, 0.80f) };
        private readonly TouchButton _reload = new() { Label = "RELOAD", Tint = new Color(0.55f, 0.55f, 0.60f) };
        private readonly TouchButton _swap = new() { Label = "SWAP", Tint = new Color(0.82f, 0.74f, 0.52f) };
        private readonly TouchButton _melee = new() { Label = "MELEE", Tint = new Color(0.35f, 0.80f, 0.62f) };
        private readonly TouchButton _grenade = new() { Label = "GRENADE", Tint = new Color(0.95f, 0.52f, 0.22f) };
        private readonly TouchButton _slam = new() { Label = "SLAM", Tint = new Color(0.92f, 0.36f, 0.62f) };
        private readonly TouchButton _ability1 = new() { Label = "A1", Tint = new Color(0.95f, 0.78f, 0.25f) };
        private readonly TouchButton _ability2 = new() { Label = "A2", Tint = new Color(0.75f, 0.45f, 0.95f) };
        private readonly TouchButton _ultimate = new() { Label = "ULT", Tint = new Color(1f, 0.25f, 0.35f) };
        private readonly TouchButton _rematch = new() { Label = "REMATCH", Tint = new Color(1f, 0.55f, 0.20f) };
        private readonly TouchButton[] _buttons;

        private int _stickFinger = -1;
        private Vector2 _stickBase;
        private Vector2 _stickOffset;
        private Vector2 _stickVector;

        private int _lookFinger = -1;
        private const int MouseFinger = 1000;
        private bool _mouseHeld;
        private Vector2 _mousePosition;

        private float _scale = 1f;
        private float _width = 1280f;
        private float _height = LogicalHeight;
        private Vector2 _stickHome = new Vector2(137.5f, 196f);
        private float _appliedButtonScale = -1f;
        private bool _appliedLeftHanded;
        private bool _uiVisible;
        private bool _forced;
        private bool _showRematch;
        private float _lookYaw;
        private float _lookPitch;

        private Texture2D? _disc;
        private Texture2D? _ring;
        private GUIStyle? _labelStyle;

        public TouchControls()
        {
            _buttons = new[]
            {
                _fire, _fire2, _jump, _jet, _reload, _swap, _melee, _grenade, _slam,
                _ability1, _ability2, _ultimate
            };
            _forced = CommandLineOptions.Has("-chaosTouch") || HasQueryFlag("touch");
            _uiVisible = Application.isMobilePlatform || _forced ||
                         (Input.touchSupported && SystemInfo.deviceType == DeviceType.Handheld);
            Layout();
        }

        /// <summary>Logical-to-pixel factor shared with the HUD.</summary>
        public static float UiScale => Mathf.Clamp(Screen.height / LogicalHeight, 0.45f, 4f);

        /// <summary>Touch input exists on this device (or was forced by switch/URL).</summary>
        public bool TouchAvailable =>
            Input.touchSupported || Application.isMobilePlatform || _forced;

        /// <summary>True once a touch has been seen or on a mobile device, so desktop stays mouse-driven.</summary>
        public bool UiVisible => _uiVisible;

        public float MoveX => _stickVector.x;
        public float MoveY => _stickVector.y;
        public bool FireHeld => _fire.Held || _fire2.Held;
        public bool JumpHeld => _jump.Held;
        public bool JetHeld => _jet.Held;
        public bool MeleeHeld => _melee.Held;
        public bool GrenadeHeld => _grenade.Held;

        public bool ShowRematch
        {
            get => _showRematch;
            set
            {
                if (_showRematch == value) return;
                _showRematch = value;
                if (value) ReleaseGameButtons();
            }
        }

        /// <summary>
        /// Per-frame aim drag in degrees: +yaw turns right, +pitch looks up.
        /// Consumed once per rendered frame and before the simulation ticks.
        /// </summary>
        public void ConsumeLook(out float yawDegrees, out float pitchDegrees)
        {
            yawDegrees = _lookYaw;
            pitchDegrees = _lookPitch;
            _lookYaw = 0f;
            _lookPitch = 0f;
        }

        public bool ConsumeReload() => Consume(_reload);
        public bool ConsumeSwap() => Consume(_swap);
        public bool ConsumeMelee() => Consume(_melee);
        public bool ConsumeGrenade() => Consume(_grenade);
        public bool ConsumeAirSlam() => Consume(_slam);
        public bool ConsumeAbility1() => Consume(_ability1);
        public bool ConsumeAbility2() => Consume(_ability2);
        public bool ConsumeUltimate() => Consume(_ultimate);
        public bool ConsumeRematch() => Consume(_rematch);

        /// <summary>Drops queued one-shot presses, e.g. while the player is dead.</summary>
        public void DiscardPresses()
        {
            _reload.Pressed = false;
            _swap.Pressed = false;
            _melee.Pressed = false;
            _grenade.Pressed = false;
            _slam.Pressed = false;
            _ability1.Pressed = false;
            _ability2.Pressed = false;
            _ultimate.Pressed = false;
        }

        /// <summary>Releases every held/pressed input, e.g. when opening the pause overlay.</summary>
        public void ResetInput()
        {
            ReleaseGameButtons();
        }

        private static bool Consume(TouchButton button)
        {
            if (!button.Pressed) return false;
            button.Pressed = false;
            return true;
        }

        private static bool HasQueryFlag(string key)
        {
            try
            {
                string url = Application.absoluteURL;
                if (string.IsNullOrEmpty(url)) return false;
                int queryStart = url.IndexOf('?');
                if (queryStart < 0) return false;

                string query = url.Substring(queryStart + 1);
                int hash = query.IndexOf('#');
                if (hash >= 0) query = query.Substring(0, hash);

                foreach (string pair in query.Split('&'))
                {
                    int equals = pair.IndexOf('=');
                    string name = equals < 0 ? pair : pair.Substring(0, equals);
                    string value = equals < 0 ? "1" : pair.Substring(equals + 1);
                    if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) continue;
                    if (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch (Exception)
            {
                // URL inspection is best-effort only.
            }
            return false;
        }

        private void Layout()
        {
            _height = LogicalHeight;
            _scale = UiScale;
            _width = Mathf.Max(Screen.width / _scale, 320f);
            float w = _width;
            float h = LogicalHeight;
            float sizeScale = AppSettings.TouchButtonScale;

            if (w >= 1400f)
            {
                // Play-test sketch layout for modern tall phones (18:9 and
                // wider). The stick sits low in the bottom-left corner and the
                // right-hand buttons run up two rising diagonals: RELOAD - A1 -
                // A2 - ULT, with FIRE - JUMP - JET stacked along the right
                // edge. x is a fraction of the logical width, y of the height.
                _stickHome = new Vector2(0.11f * w, 0.175f * h);
                Place(_fire, 0.935f * w, 0.135f * h, 84f * sizeScale, w);
                // Left-side second FIRE sits just above the movement circle so
                // the left thumb can shoot while the right thumb aims/fires.
                Place(_fire2, _stickHome.x, 0.44f * h, 60f * sizeScale, w);
                Place(_jump, 0.950f * w, 0.345f * h, 56f * sizeScale, w);
                Place(_jet, 0.960f * w, 0.530f * h, 56f * sizeScale, w);
                Place(_reload, 0.615f * w, 0.125f * h, 46f * sizeScale, w);
                Place(_swap, 0.83f * w, 0.125f * h, 50f * sizeScale, w);
                // MELEE sits left of centre so the centre-bottom HUD
                // (weapon preview + health/fuel bars) stays clear.
                Place(_melee, 0.30f * w, 0.16f * h, 54f * sizeScale, w);
                Place(_grenade, 0.50f * w, 0.40f * h, 52f * sizeScale, w);
                Place(_slam, 0.47f * w, 0.62f * h, 46f * sizeScale, w);
                Place(_ability1, 0.705f * w, 0.205f * h, 54f * sizeScale, w);
                Place(_ability2, 0.755f * w, 0.415f * h, 54f * sizeScale, w);
                Place(_ultimate, 0.845f * w, 0.575f * h, 60f * sizeScale, w);
            }
            else
            {
                // Narrower (16:9 phones, 4:3 tablets) keep the compact
                // bottom-right cluster so the circles never overlap. SWAP sits
                // in the bottom-right corner and MELEE just right of the stick,
                // leaving the centre-bottom HUD clear.
                _stickHome = new Vector2(0.1375f * w, 0.272f * h);
                Place(_fire, w - 118f, 198f, 88f * sizeScale, w);
                Place(_fire2, _stickHome.x, 0.56f * h, 60f * sizeScale, w);
                Place(_jump, w - 272f, 112f, 62f * sizeScale, w);
                Place(_jet, w - 208f, 352f, 62f * sizeScale, w);
                Place(_reload, w - 342f, 246f, 48f * sizeScale, w);
                Place(_melee, _stickHome.x + 250f, 96f, 54f * sizeScale, w);
                Place(_grenade, 0.33f * w, 240f, 50f * sizeScale, w);
                Place(_slam, 0.40f * w, 350f, 46f * sizeScale, w);
                Place(_swap, w - 76f, 52f, 42f * sizeScale, w);
                Place(_ability1, w - 438f, 110f, 56f * sizeScale, w);
                Place(_ability2, w - 454f, 256f, 56f * sizeScale, w);
                Place(_ultimate, w - 366f, 390f, 64f * sizeScale, w);
            }

            _rematch.X = w * 0.5f; _rematch.Y = 230f; _rematch.R = 92f * sizeScale;

            // Left-handed mode mirrors the whole touch layout horizontally
            // (stick on the right, action cluster on the left).
            if (AppSettings.LeftHanded)
            {
                _stickHome.x = w - _stickHome.x;
                MirrorForLeftHanded(_fire, w);
                MirrorForLeftHanded(_fire2, w);
                MirrorForLeftHanded(_jump, w);
                MirrorForLeftHanded(_jet, w);
                MirrorForLeftHanded(_reload, w);
                MirrorForLeftHanded(_swap, w);
                MirrorForLeftHanded(_melee, w);
                MirrorForLeftHanded(_grenade, w);
                MirrorForLeftHanded(_slam, w);
                MirrorForLeftHanded(_ability1, w);
                MirrorForLeftHanded(_ability2, w);
                MirrorForLeftHanded(_ultimate, w);
            }

            _appliedButtonScale = sizeScale;
            _appliedLeftHanded = AppSettings.LeftHanded;
        }

        private static void MirrorForLeftHanded(TouchButton button, float width)
        {
            button.X = width - button.X;
        }

        /// <summary>Places a button in logical (bottom-origin) coordinates, kept fully on screen.</summary>
        private static void Place(TouchButton button, float x, float y, float radius, float width)
        {
            button.R = radius;
            button.X = Mathf.Clamp(x, radius + 8f, width - radius - 8f);
            button.Y = Mathf.Clamp(y, radius + 8f, LogicalHeight - radius - 8f);
        }

        public void Update()
        {
            if (!TouchAvailable)
            {
                ResetAll();
                return;
            }

            if (Mathf.Abs(Screen.height / UiScale - _height) > 0.5f ||
                Mathf.Abs(Screen.width / UiScale - _width) > 0.5f ||
                Mathf.Abs(AppSettings.TouchButtonScale - _appliedButtonScale) > 0.001f ||
                AppSettings.LeftHanded != _appliedLeftHanded)
            {
                Layout();
            }

            int count = Input.touchCount;
            if (count > 0 && !_uiVisible)
            {
                _uiVisible = true;
            }

            for (int i = 0; i < count; i++)
            {
                Touch touch = Input.GetTouch(i);
                // Unity touch positions use the same bottom-left origin as the
                // rest of the logical layout, so only the scale is applied.
                float px = touch.position.x / _scale;
                float py = touch.position.y / _scale;
                var position = new Vector2(px, py);

                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        Begin(touch.fingerId, position);
                        break;
                    case TouchPhase.Moved:
                        Move(touch.fingerId, position, touch.deltaPosition / _scale);
                        break;
                    case TouchPhase.Stationary:
                        Move(touch.fingerId, position, Vector2.zero);
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        End(touch.fingerId);
                        break;
                }
            }

            // The forced-touch preview (?touch=1 / -chaosTouch) runs on desktop
            // browsers without a touchscreen. Drive the same controls with the
            // mouse so the layout can be tried (and tested) without a phone.
            if (count == 0 && _forced && !Input.touchSupported)
            {
                UpdateMousePointer();
            }
        }

        private void UpdateMousePointer()
        {
            Vector2 position = Input.mousePosition / _scale;
            if (Input.GetMouseButtonDown(0))
            {
                _mouseHeld = true;
                Begin(MouseFinger, position);
            }
            else if (_mouseHeld && Input.GetMouseButton(0))
            {
                Move(MouseFinger, position, position - _mousePosition);
            }
            else if (_mouseHeld && Input.GetMouseButtonUp(0))
            {
                End(MouseFinger);
                _mouseHeld = false;
            }

            _mousePosition = position;
        }

        private void Begin(int fingerId, Vector2 position)
        {
            if (_showRematch)
            {
                if (Hit(_rematch, position))
                {
                    _rematch.Finger = fingerId;
                    _rematch.Held = true;
                    _rematch.Pressed = true;
                }
                return;
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                TouchButton button = _buttons[i];
                if (button.Finger >= 0 || !Hit(button, position)) continue;
                button.Finger = fingerId;
                button.Held = true;
                button.Pressed = true;
                return;
            }

            bool inStickZone = AppSettings.LeftHanded
                ? position.x > _width * (1f - StickZoneWidth)
                : position.x < _width * StickZoneWidth;
            if (_stickFinger < 0 &&
                inStickZone &&
                position.y < _height * StickZoneHeight)
            {
                _stickFinger = fingerId;
                _stickBase = position;
                _stickOffset = Vector2.zero;
                _stickVector = Vector2.zero;
                return;
            }

            if (_lookFinger < 0)
            {
                _lookFinger = fingerId;
            }
        }

        private void Move(int fingerId, Vector2 position, Vector2 delta)
        {
            if (fingerId == _stickFinger)
            {
                const float radius = 112f;
                Vector2 offset = position - _stickBase;
                if (offset.sqrMagnitude > radius * radius)
                {
                    offset = offset.normalized * radius;
                }
                _stickOffset = offset;
                Vector2 v = offset / radius;
                float magnitude = v.magnitude;
                _stickVector = magnitude < DeadZone ? Vector2.zero : v;
                return;
            }

            // The first (right-hand) FIRE button also steers the camera while
            // it is held, so one thumb can track a target while shooting. The
            // second left-side FIRE button leaves the right thumb free to drag
            // anywhere else on screen.
            if ((fingerId == _lookFinger || fingerId == _fire.Finger) && delta.sqrMagnitude > 0f)
            {
                // Touch positions and deltas are measured from the bottom of
                // the screen: dragging up (positive delta.y) looks up, and
                // dragging right (positive delta.x) turns right.
                float sensitivity = AppSettings.AimSensitivity;
                _lookYaw += delta.x * LookDegreesPerUnit * sensitivity;
                _lookPitch += delta.y * LookDegreesPerUnit * sensitivity;
            }
        }

        private void End(int fingerId)
        {
            if (fingerId == _stickFinger)
            {
                _stickFinger = -1;
                _stickOffset = Vector2.zero;
                _stickVector = Vector2.zero;
            }
            if (fingerId == _lookFinger) _lookFinger = -1;

            if (_rematch.Finger == fingerId)
            {
                _rematch.Finger = -1;
                _rematch.Held = false;
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                TouchButton button = _buttons[i];
                if (button.Finger != fingerId) continue;
                button.Finger = -1;
                button.Held = false;
            }
        }

        private void ReleaseGameButtons()
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                TouchButton button = _buttons[i];
                button.Finger = -1;
                button.Held = false;
                button.Pressed = false;
            }
            _stickFinger = -1;
            _stickOffset = Vector2.zero;
            _stickVector = Vector2.zero;
            _lookFinger = -1;
            _mouseHeld = false;
            DiscardPresses();
        }

        private void ResetAll()
        {
            ReleaseGameButtons();
            _rematch.Finger = -1;
            _rematch.Held = false;
            _rematch.Pressed = false;
        }

        private static bool Hit(TouchButton button, Vector2 position)
        {
            float dx = position.x - button.X;
            float dy = position.y - button.Y;
            float r = button.R * 1.10f;
            return dx * dx + dy * dy <= r * r;
        }

        private void EnsureTextures()
        {
            if (_disc is not null && _ring is not null && _labelStyle is not null) return;

            _disc = MakeCircle(64, false);
            _ring = MakeCircle(64, true);
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        private static Texture2D MakeCircle(int size, bool ring)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((0.94f - d) / 0.06f);
                    if (ring)
                    {
                        float inner = Mathf.Clamp01((d - 0.86f) / 0.05f);
                        alpha *= inner;
                    }
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// Draws the controls. Call from OnGUI inside the HUD's scaled matrix
        /// (logical units, y measured from the bottom of the screen).
        /// </summary>
        public void Draw()
        {
            if (!_uiVisible) return;
            EnsureTextures();

            if (Screen.height > Screen.width)
            {
                Color previous = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.78f);
                GUI.DrawTexture(new Rect(0f, LogicalHeight * 0.5f - 52f, _width + 40f, 104f), Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(new Rect(0f, LogicalHeight * 0.5f - 24f, _width, 48f),
                    "Rotate your device to landscape", _labelStyle);
                return;
            }

            // Floating stick: its base sits where the thumb first landed.
            float opacity = AppSettings.TouchButtonOpacity;
            Vector2 baseCentre = _stickFinger >= 0 ? _stickBase : _stickHome;
            DrawDisc(baseCentre, 118f, new Color(1f, 1f, 1f, 0.08f * opacity), _disc!);
            DrawDisc(baseCentre, 118f, new Color(1f, 1f, 1f, 0.32f * opacity), _ring!);
            DrawDisc(baseCentre + _stickOffset, 48f, new Color(1f, 1f, 1f, 0.34f * opacity), _disc!);
            DrawDisc(baseCentre + _stickOffset, 48f, new Color(1f, 1f, 1f, 0.62f * opacity), _ring!);

            if (_showRematch)
            {
                DrawButton(_rematch, true);
                return;
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                DrawButton(_buttons[i], false);
            }
        }

        private void DrawButton(TouchButton button, bool large)
        {
            Color tint = button.Tint;
            float opacity = AppSettings.TouchButtonOpacity;
            float alpha = (button.Held ? 0.66f : 0.34f) * opacity;
            DrawDisc(new Vector2(button.X, button.Y), button.R, new Color(tint.r, tint.g, tint.b, alpha), _disc!);
            DrawDisc(new Vector2(button.X, button.Y), button.R, new Color(1f, 1f, 1f, 0.55f * opacity), _ring!);

            int fontSize = large ? 26 : Mathf.Clamp(Mathf.RoundToInt(button.R * 0.34f), 13, 20);
            _labelStyle!.fontSize = fontSize;
            // Button coordinates are bottom-origin (like DrawDisc); GUI.Label is top-origin.
            float labelY = LogicalHeight - button.Y;
            if (large)
            {
                GUI.Label(new Rect(button.X - button.R - 40f, labelY - 22f, button.R * 2f + 80f, 44f),
                    button.Label, _labelStyle);
            }
            else
            {
                GUI.Label(new Rect(button.X - button.R, labelY - 12f, button.R * 2f, 24f),
                    button.Label, _labelStyle);
            }
        }

        private void DrawDisc(Vector2 centre, float radius, Color color, Texture texture)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(
                new Rect(centre.x - radius, LogicalHeight - centre.y - radius, radius * 2f, radius * 2f),
                texture, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        /// <summary>
        /// Destroys the procedural circle textures created on first draw.
        /// Safe to call more than once; used when a networked session is torn
        /// down so repeated matches do not leak textures.
        /// </summary>
        public void Dispose()
        {
            if (_disc is not null)
            {
                UnityEngine.Object.Destroy(_disc);
                _disc = null;
            }
            if (_ring is not null)
            {
                UnityEngine.Object.Destroy(_ring);
                _ring = null;
            }
            _labelStyle = null;
        }
    }
}
