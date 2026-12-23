using System;
using UnityEngine;

namespace HommClone.Interaction
{
    /// <summary>
    /// Procedurally generates and manages crisp 32x32 RGBA32 HoMM V-style combat cursors
    /// (8-way directional melee swords with angular hysteresis, classic archery arrow,
    /// movement marker, and OS default) using deferred per-frame application so
    /// Cursor.SetCursor is ONLY invoked when the final cursor state actually changes.
    /// </summary>
    public sealed class BattleCursorManager : IDisposable
    {
        private enum CursorKind
        {
            Default = 0,
            Move = 1,
            Ranged = 2,
            Melee = 3,
            Ability = 4
        }

        private const int Size = 32;
        // Standard 8-way half-sector is 22.5 deg; +8 deg hysteresis prevents boundary flicker.
        private const float MeleeDirectionHoldDegrees = 30.5f;

        private Texture2D[] _meleeCursors;
        private Vector2[] _meleeHotspots;
        private Texture2D _rangedCursor;
        private Vector2 _rangedHotspot;
        private Texture2D _moveCursor;
        private Texture2D _abilityCursor;
        private bool _initialized;

        // Currently applied OS cursor state
        private CursorKind _activeKind = CursorKind.Default;
        private int _activeMeleeDir = -1;

        // Desired cursor state accumulated during the current frame
        private CursorKind _pendingKind = CursorKind.Default;
        private int _pendingMeleeDir = -1;

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _meleeCursors = new Texture2D[8];
            _meleeHotspots = new Vector2[8];

            for (int i = 0; i < 8; i++)
            {
                float angleDeg = i * 45f; // 0=E, 45=NE, 90=N, 135=NW, 180=W, 225=SW, 270=S, 315=SE
                _meleeCursors[i] = BuildMeleeSwordCursor(angleDeg, out _meleeHotspots[i]);
            }

            _rangedCursor = BuildRangedArrowCursor(out _rangedHotspot);
            _moveCursor = BuildMoveCursor();
            _abilityCursor = BuildAbilityCursor();
        }

        /// <summary>
        /// Resets the pending cursor for this frame to Default without touching the OS cursor yet.
        /// Pair with ApplyPending() at the end of Update() so Cursor.SetCursor is never called twice per frame.
        /// </summary>
        public void BeginFrame()
        {
            _pendingKind = CursorKind.Default;
            _pendingMeleeDir = -1;
        }

        public void SetDefault()
        {
            _pendingKind = CursorKind.Default;
            _pendingMeleeDir = -1;
        }

        public void SetMove()
        {
            EnsureInitialized();
            _pendingKind = CursorKind.Move;
            _pendingMeleeDir = -1;
        }

        public void SetRanged()
        {
            EnsureInitialized();
            _pendingKind = CursorKind.Ranged;
            _pendingMeleeDir = -1;
        }

        public void SetAbility()
        {
            EnsureInitialized();
            _pendingKind = CursorKind.Ability;
            _pendingMeleeDir = -1;
        }

        /// <summary>
        /// Requests one of the 8 pre-rotated directional sword cursors pointing from approachWorldPos
        /// into enemyWorldPos in screen space, with angular hysteresis to prevent boundary flicker.
        /// </summary>
        public void SetMeleeDirection(Vector3 approachWorldPos, Vector3 enemyWorldPos, Camera cam)
        {
            EnsureInitialized();

            Vector2 dir;
            if (cam != null)
            {
                Vector3 aScreen = cam.WorldToScreenPoint(approachWorldPos);
                Vector3 eScreen = cam.WorldToScreenPoint(enemyWorldPos);
                dir = new Vector2(eScreen.x - aScreen.x, eScreen.y - aScreen.y);
            }
            else
            {
                dir = new Vector2(enemyWorldPos.x - approachWorldPos.x, enemyWorldPos.z - approachWorldPos.z);
            }

            int dirIndex = (_activeKind == CursorKind.Melee && _activeMeleeDir >= 0) ? _activeMeleeDir : 0;
            if (dir.sqrMagnitude > 0.0001f)
            {
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                if (angleDeg < 0f) angleDeg += 360f;

                if (_activeKind == CursorKind.Melee && _activeMeleeDir >= 0)
                {
                    float currentSectorAngle = _activeMeleeDir * 45f;
                    float angularDiff = Mathf.Abs(Mathf.DeltaAngle(angleDeg, currentSectorAngle));
                    if (angularDiff <= MeleeDirectionHoldDegrees)
                    {
                        dirIndex = _activeMeleeDir;
                    }
                    else
                    {
                        dirIndex = Mathf.RoundToInt(angleDeg / 45f) % 8;
                        if (dirIndex < 0) dirIndex += 8;
                    }
                }
                else
                {
                    dirIndex = Mathf.RoundToInt(angleDeg / 45f) % 8;
                    if (dirIndex < 0) dirIndex += 8;
                }
            }

            _pendingKind = CursorKind.Melee;
            _pendingMeleeDir = dirIndex;
        }

        /// <summary>
        /// Commits the pending cursor to the OS ONLY if the cursor kind or melee direction actually changed.
        /// </summary>
        public void ApplyPending()
        {
            if (_pendingKind == _activeKind &&
                (_pendingKind != CursorKind.Melee || _pendingMeleeDir == _activeMeleeDir))
            {
                return;
            }

            _activeKind = _pendingKind;
            _activeMeleeDir = _pendingMeleeDir;

            switch (_activeKind)
            {
                case CursorKind.Default:
                    Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                    break;
                case CursorKind.Move:
                    EnsureInitialized();
                    Cursor.SetCursor(_moveCursor, new Vector2(16f, 16f), CursorMode.Auto);
                    break;
                case CursorKind.Ability:
                    EnsureInitialized();
                    Cursor.SetCursor(_abilityCursor, new Vector2(16f, 16f), CursorMode.Auto);
                    break;
                case CursorKind.Ranged:
                    EnsureInitialized();
                    Cursor.SetCursor(_rangedCursor, _rangedHotspot, CursorMode.Auto);
                    break;
                case CursorKind.Melee:
                    EnsureInitialized();
                    int idx = Mathf.Clamp(_activeMeleeDir, 0, 7);
                    Cursor.SetCursor(_meleeCursors[idx], _meleeHotspots[idx], CursorMode.Auto);
                    break;
            }
        }

        public void ForceResetDefault()
        {
            _pendingKind = CursorKind.Default;
            _pendingMeleeDir = -1;
            if (_activeKind != CursorKind.Default)
            {
                _activeKind = CursorKind.Default;
                _activeMeleeDir = -1;
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        public void Dispose()
        {
            _pendingKind = CursorKind.Default;
            _pendingMeleeDir = -1;
            _activeKind = CursorKind.Default;
            _activeMeleeDir = -1;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);

            if (_meleeCursors != null)
            {
                for (int i = 0; i < _meleeCursors.Length; i++)
                {
                    if (_meleeCursors[i] != null)
                    {
                        UnityEngine.Object.Destroy(_meleeCursors[i]);
                        _meleeCursors[i] = null;
                    }
                }
                _meleeCursors = null;
            }

            if (_rangedCursor != null)
            {
                UnityEngine.Object.Destroy(_rangedCursor);
                _rangedCursor = null;
            }

            if (_moveCursor != null)
            {
                UnityEngine.Object.Destroy(_moveCursor);
                _moveCursor = null;
            }

            if (_abilityCursor != null)
            {
                UnityEngine.Object.Destroy(_abilityCursor);
                _abilityCursor = null;
            }

            _initialized = false;
        }

        #region Procedural 32x32 Cursor Generators
        /// <summary>
        /// Builds a golden aiming ring with four spikes around an azure spark, for activated abilities.
        /// </summary>
        private static Texture2D BuildAbilityCursor()
        {
            Color[] pixels = new Color[Size * Size];
            Color goldBright = new Color(0.97f, 0.80f, 0.30f, 1f);
            Color goldDark = new Color(0.72f, 0.52f, 0.16f, 1f);
            Color spark = new Color(0.55f, 0.90f, 1.00f, 1f);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Abs(x - 15.5f);
                    float dy = Mathf.Abs(y - 15.5f);
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    Color color = Color.clear;
                    if (radius >= 8.5f && radius <= 11f) color = y > 15 ? goldBright : goldDark;
                    if (Mathf.Min(dx, dy) <= 1.2f && radius >= 5.5f && radius <= 14.5f) color = goldBright;
                    if (dx + dy <= 3.2f) color = spark;
                    pixels[y * Size + x] = color;
                }
            }
            ApplySilhouetteOutline(pixels, new Color(0.05f, 0.04f, 0.03f, 0.96f));
            return CreateCursorTexture("Cursor_Ability", pixels);
        }

        private static Texture2D BuildMeleeSwordCursor(float angleDeg, out Vector2 hotspot)
        {
            Color[] pixels = new Color[Size * Size];
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float cx = 15.5f;
            float cy = 15.5f;

            Color steelBright = new Color(0.95f, 0.97f, 1.00f, 1f);
            Color steelMid = new Color(0.70f, 0.75f, 0.82f, 1f);
            Color goldBright = new Color(0.97f, 0.80f, 0.30f, 1f);
            Color goldDark = new Color(0.72f, 0.52f, 0.16f, 1f);
            Color gripLeather = new Color(0.45f, 0.22f, 0.12f, 1f);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;

                    // Local sword coords: u along blade (+u = tip), v perpendicular
                    float u = dx * cos + dy * sin;
                    float v = -dx * sin + dy * cos;
                    float absV = Mathf.Abs(v);

                    Color col = Color.clear;

                    // Tapered steel blade (u in -3..+13.2)
                    if (u >= -3.0f && u <= 13.2f)
                    {
                        float halfW = u > 9.0f
                            ? Mathf.Lerp(2.15f, 0.25f, (u - 9.0f) / 4.2f)
                            : Mathf.Lerp(2.35f, 2.15f, (u + 3.0f) / 12.0f);

                        if (absV <= halfW)
                        {
                            col = (v >= 0f) ? steelBright : steelMid;
                        }
                    }

                    // Gold crossguard (u in -5.2..-2.6, |v| <= 6.2)
                    if (u >= -5.2f && u <= -2.6f && absV <= 6.2f)
                    {
                        col = (absV > 4.2f || u < -4.2f) ? goldDark : goldBright;
                    }

                    // Leather grip (u in -10.2..-5.2, |v| <= 1.5)
                    if (u >= -10.2f && u < -5.2f && absV <= 1.45f)
                    {
                        col = gripLeather;
                    }

                    // Gold pommel (circle around u = -11.4, v = 0, radius 2.2)
                    float pu = u + 11.4f;
                    if ((pu * pu + v * v) <= 4.8f)
                    {
                        col = ((pu * pu + v * v) <= 1.9f) ? goldBright : goldDark;
                    }

                    pixels[y * Size + x] = col;
                }
            }

            ApplySilhouetteOutline(pixels, new Color(0.05f, 0.04f, 0.03f, 0.96f));

            float tipTexX = cx + cos * 11.5f;
            float tipTexY = cy + sin * 11.5f;
            hotspot = new Vector2(
                Mathf.Clamp(tipTexX, 2f, Size - 3f),
                Mathf.Clamp((Size - 1f) - tipTexY, 2f, Size - 3f));

            return CreateCursorTexture("Cursor_Melee_" + Mathf.RoundToInt(angleDeg), pixels);
        }

        /// <summary>
        /// Builds a classic HoMM-style diagonal archery arrow pointing toward the top-left hotspot:
        /// sharp metallic arrowhead at top-left, warm oak/gold wooden shaft, and feathered fletching at bottom-right.
        /// </summary>
        private static Texture2D BuildRangedArrowCursor(out Vector2 hotspot)
        {
            Color[] pixels = new Color[Size * Size];
            // Arrow points toward top-left in Unity bottom-left texture space: angle = 135 deg (-0.707, +0.707)
            float rad = 135f * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float cx = 15.5f;
            float cy = 15.5f;

            Color steelBright = new Color(0.96f, 0.98f, 1.00f, 1f);
            Color steelMid = new Color(0.68f, 0.74f, 0.82f, 1f);
            Color shaftLight = new Color(0.84f, 0.64f, 0.30f, 1f);
            Color shaftDark = new Color(0.58f, 0.39f, 0.16f, 1f);
            Color goldCollar = new Color(0.98f, 0.82f, 0.32f, 1f);
            Color featherIvory = new Color(0.95f, 0.91f, 0.82f, 1f);
            Color featherCrimson = new Color(0.84f, 0.22f, 0.18f, 1f);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;

                    // Local arrow coords: +u toward top-left tip, -u toward bottom-right fletching
                    float u = dx * cos + dy * sin;
                    float v = -dx * sin + dy * cos;
                    float absV = Mathf.Abs(v);

                    Color col = Color.clear;

                    // Wooden shaft (u in -13.0..+6.8)
                    if (u >= -13.0f && u <= 6.8f && absV <= 1.35f)
                    {
                        col = (v >= 0f) ? shaftLight : shaftDark;
                    }

                    // Gold binding collar right behind the arrowhead (u in 4.6..6.4)
                    if (u >= 4.6f && u <= 6.4f && absV <= 1.75f)
                    {
                        col = goldCollar;
                    }

                    // Sharp metallic barbed arrowhead at top-left (u in 5.8..15.2)
                    if (u >= 5.8f && u <= 15.2f)
                    {
                        float t = (u - 5.8f) / 9.4f; // 0 at base, 1 at tip
                        float halfW = Mathf.Lerp(5.4f, 0.2f, t);
                        // Slight inward barb notch at the rear of the arrowhead
                        bool insideBarbCut = (u < 7.6f && absV < 2.2f);
                        if (absV <= halfW && !insideBarbCut)
                        {
                            col = (v >= 0f) ? steelBright : steelMid;
                        }
                    }

                    // Feathered fletching vanes at bottom-right (u in -14.2..-6.2)
                    if (u >= -14.2f && u <= -6.2f)
                    {
                        // Swept-back feather profile (widest near rear u=-11..-13, tapering forward toward shaft)
                        float fT = (u + 14.2f) / 8.0f; // 0 at tail, 1 toward shaft
                        float vaneOuter = Mathf.Lerp(5.2f, 1.3f, fT);
                        float vaneInner = 1.15f;
                        if (absV >= vaneInner && absV <= vaneOuter)
                        {
                            // Swept stripe pattern: ivory feather with crimson band near rear
                            bool isCrimsonStripe = (u + absV * 0.45f) < -10.4f;
                            col = isCrimsonStripe ? featherCrimson : featherIvory;
                        }
                    }

                    // Gold nock at tail tip
                    if (u >= -14.5f && u < -12.6f && absV <= 1.55f)
                    {
                        col = goldCollar;
                    }

                    pixels[y * Size + x] = col;
                }
            }

            ApplySilhouetteOutline(pixels, new Color(0.05f, 0.04f, 0.03f, 0.96f));

            // Hotspot right at the top-left arrowhead tip
            float tipTexX = cx + cos * 14.2f;
            float tipTexY = cy + sin * 14.2f;
            hotspot = new Vector2(
                Mathf.Clamp(tipTexX, 1f, Size - 2f),
                Mathf.Clamp((Size - 1f) - tipTexY, 1f, Size - 2f));

            return CreateCursorTexture("Cursor_Ranged_Arrow", pixels);
        }

        private static Texture2D BuildMoveCursor()
        {
            Color[] pixels = new Color[Size * Size];
            Color emeraldBright = new Color(0.30f, 0.88f, 0.42f, 1f);
            Color emeraldDark = new Color(0.14f, 0.56f, 0.24f, 1f);
            Color goldTrim = new Color(0.96f, 0.82f, 0.34f, 1f);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Abs(x - 15.5f);
                    Color col = Color.clear;

                    if (y >= 16 && y <= 26 && dx <= 4.2f)
                    {
                        col = (y >= 23) ? goldTrim : ((x < 16) ? emeraldBright : emeraldDark);
                    }

                    if (y >= 4 && y <= 16)
                    {
                        float halfW = (y - 4f) * 0.85f;
                        if (dx <= halfW)
                        {
                            col = (x < 16) ? emeraldBright : emeraldDark;
                        }
                    }

                    pixels[y * Size + x] = col;
                }
            }

            ApplySilhouetteOutline(pixels, new Color(0.05f, 0.04f, 0.03f, 0.96f));
            return CreateCursorTexture("Cursor_Move", pixels);
        }

        private static void ApplySilhouetteOutline(Color[] pixels, Color outlineColor)
        {
            bool[] opaque = new bool[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                opaque[i] = pixels[i].a > 0.5f;
            }

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int idx = y * Size + x;
                    if (opaque[idx]) continue;

                    bool touches = false;
                    for (int oy = -1; oy <= 1 && !touches; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= Size) continue;
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oy == 0) continue;
                            int nx = x + ox;
                            if (nx < 0 || nx >= Size) continue;
                            if (opaque[ny * Size + nx])
                            {
                                touches = true;
                                break;
                            }
                        }
                    }

                    if (touches)
                    {
                        pixels[idx] = outlineColor;
                    }
                }
            }
        }

        private static Texture2D CreateCursorTexture(string texName, Color[] pixels)
        {
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: false);
            tex.name = texName;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }
        #endregion
    }
}
