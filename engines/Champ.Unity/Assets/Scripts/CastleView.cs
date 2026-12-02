using Champ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Champ.Unity
{
    public sealed partial class CastleView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // A restart reloads the scene, which takes every object built at runtime with it;
            // the view has to come back with each load, not just the first.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureView();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureView();

        static void EnsureView()
        {
            if (FindObjectOfType<CastleView>() != null)
                return;
            var go = new GameObject("CastleView");
            go.AddComponent<CastleView>();
        }

        // F11: borderless fullscreen at the desktop's own resolution, or back to a window. The
        // player remembers the last mode between runs, so the choice sticks.
        static void ToggleFullscreen()
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }

        // A fresh game: the scene reloaded from scratch, the view rebuilding a new world in Start.
        static void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        const float WallHeight = 2.2f;
        const float FloorHeight = 0.15f;
        const float CameraHeight = 30f;
        // Lift between successive ground patches. Kept tiny: there are ten patches now, and the
        // whole stack is height a prop or the hero's light would otherwise have to account for.
        const float SurfaceStep = 0.005f;
        const float TorchHeight = 1.6f;
        // Tints the torch lights, the hero's own light and the ambient floor, so unlit ground
        // reads as the same firelight everything else is bathed in, only fainter.
        static readonly Color TorchColor = new Color(1f, 0.63f, 0.31f);

        // The hero carries his own light: a torch's colour, far broader and far flatter. Range is
        // the only knob for the shape of it -- built-in point lights attenuate as
        // 1/(1 + 25(d/range)^2), a function of the ratio alone, so a longer range does not merely
        // push the edge out, it slows the whole falloff. At 10x a torch he keeps roughly two thirds
        // of his light ten units out and a third at twenty, where 5x left 0.46 and 0.15. Past about
        // 15x the curve is flat enough across the view that it stops reading as a pool travelling
        // with him and starts reading as the world simply being brighter.
        //
        // It costs nothing at his feet: attenuation is 1 at the light itself whatever the range, so
        // the sum there stays 1.75 with the ambient floor. That headroom is the point -- gamma space
        // clips the sum of the lights at white and the brightest ground clips past about 2.1, and a
        // hero bright enough to saturate the ground he stands on would leave a torch beside him
        // nothing to add, making "next to a torch" look identical to "alone".
        const float HeroLightRange = CastleWorld.TorchRange * 10f;   // 70
        const float HeroLightIntensity = 1.4f;                        // a torch is 1.5
        const float HeroLightHeight = 1.2f;                           // about his own height

        CastleWorld _world;
        CameraFollow _follow;
        Camera _camera;
        Transform _hero;
        Transform _heroLight;
        Light _heroLightComponent;
        Material _blockMaterial;
        Texture2D[] _surfaceTextures;
        Material[] _groundMaterials;
        Sprite _flameSprite;
        Sprite _torchFlameSprite;
        Material _cutoutMaterial;
        readonly System.Collections.Generic.Dictionary<(PropKind, int), Material> _propMaterials =
            new System.Collections.Generic.Dictionary<(PropKind, int), Material>();
        GUIStyle _labelStyle;
        GUIStyle _hintStyle;

        // Debug speed-up: F4 doubles up to this, F3 drops back to 1x.
        const float MaxSpeed = 16f;

        // Longest single sim step, in game seconds; longer frames are cut into steps of this.
        const float MaxStep = 1f / 60f;

        // Every blow that landed across this frame's steps, for damage numbers.
        readonly System.Collections.Generic.List<Hit> _frameHits = new System.Collections.Generic.List<Hit>();

        // Everything gathered across this frame's steps, for "+1" text over whoever gathered it.
        readonly System.Collections.Generic.List<Gain> _frameGains = new System.Collections.Generic.List<Gain>();

        // Announcements, shown big across the top of the screen for a few seconds each.
        struct Toast
        {
            public string Text;
            public float Born;
        }

        const float ToastLife = 5f;
        readonly System.Collections.Generic.List<Toast> _toasts = new System.Collections.Generic.List<Toast>();
        GUIStyle _hudStyle;
        GUIStyle _smallStyle;
        readonly System.Collections.Generic.List<Rect> _placedLabels = new System.Collections.Generic.List<Rect>();

        void Start()
        {
            _world = new CastleWorld();
            _follow = new CameraFollow(_world.Bounds, _world.Hero);

            EnsureCamera();
            EnsureNight();

            // Surfaces are ordered back-to-front; lifting patch i by its index keeps
            // elevation in step with paint order so overlapping ground never z-fights.
            // The topmost patch lands at FloorHeight, where the lone floor slab used to be.
            for (var i = 0; i < _world.Surfaces.Count; i++)
            {
                var surface = _world.Surfaces[i];
                CreateGround(
                    surface.Box,
                    FloorHeight + (i - (_world.Surfaces.Count - 1)) * SurfaceStep,
                    surface.Kind,
                    "Surface " + i);
            }

            for (var i = 0; i < _world.Props.Count; i++)
                CreateProp(_world.Props[i], "Prop " + i);

            for (var i = 0; i < _world.Walls.Count; i++)
            {
                var box = _world.Walls[i];
                var wall = CreateBlock(box, 0f, WallHeight, Color.white, "Wall " + i, castsShadow: true);
                var wallMaterial = wall.GetComponent<Renderer>().material;
                wallMaterial.mainTexture = SurfaceTexture(SurfaceKind.Wall);
                wallMaterial.mainTextureScale = new Vector2(
                    box.W / SurfacePixels.WorldSize,
                    box.H / SurfacePixels.WorldSize);
            }

            // Built-in forward rendering lights each object with only pixelLightCount per-pixel
            // lights (4 by default) -- without this, torch pools would drop out wherever several
            // overlap one piece of ground. The + 1 is the hero's own light, which would otherwise
            // drop out of the ground wherever enough torches were already in range of it.
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount,
                _world.Torches.Count + 1 + BearerLightBudget + _world.WildSpots.Count);
            _torchFlames = new SpriteRenderer[_world.Torches.Count];
            _torchLights = new Light[_world.Torches.Count];
            _torchPhase = new float[_world.Torches.Count];
            _torchPace = new float[_world.Torches.Count];
            var flickerSeed = new System.Random(1234);
            for (var i = 0; i < _torchPhase.Length; i++)
            {
                _torchPhase[i] = (float)flickerSeed.NextDouble() * 1000f;
                _torchPace[i] = 5f + 4f * (float)flickerSeed.NextDouble();
            }

            for (var i = 0; i < _world.Torches.Count; i++)
                CreateTorch(_world.Torches[i], "Torch " + i, i);
            for (var i = 0; i < _world.WildSpots.Count; i++)
                CreateWildGlow(_world.WildSpots[i]);

            for (var i = 0; i < _world.Ruins.Count; i++)
            {
                var box = _world.Ruins[i];
                var ruin = CreateBlock(box, 0f, RuinHeight, new Color(0.7f, 0.68f, 0.75f), "Ruin " + i, castsShadow: true);
                ruin.GetComponent<Renderer>().material.mainTexture = SurfaceTexture(SurfaceKind.Wall);
            }

            CreateGloam();
            CreateThrone();
            _hero = CreateHero().transform;
            _heroRenderer = _hero.GetComponent<SpriteRenderer>();
            _heroLight = CreateHeroLight().transform;
            _swingRing = CreateSwingRing();
            CreateAudio();
        }

        // ---- Combat ----

        // How long a hit tints its target red, and how long the swing ring shows.
        const float HitFlashTime = 0.12f;
        const float SwingRingTime = 0.18f;
        static readonly Color HitTint = new Color(1f, 0.35f, 0.35f);

        // A charger winding up glows towards this; one spent after its run greys out.
        static readonly Color WindUpTint = new Color(1f, 0.6f, 0.25f);
        static readonly Color SpentTint = new Color(0.6f, 0.6f, 0.65f);

        // Monsters on a lane not yet open: warded, and shown cold blue so it reads before a blow
        // glances off them. Locked objectives' labels and prompts share the colour.
        static readonly Color WardTint = new Color(0.55f, 0.7f, 1f);

        sealed class MonsterView
        {
            public SpriteRenderer Renderer;
            public Vector3 Last;

            // The strip a charger shows along its line while it winds up. Null for non-chargers.
            public SpriteRenderer Telegraph;
        }

        readonly System.Collections.Generic.Dictionary<Monster, MonsterView> _monsterViews =
            new System.Collections.Generic.Dictionary<Monster, MonsterView>();

        SpriteRenderer _heroRenderer;
        SpriteRenderer _swingRing;
        readonly System.Collections.Generic.Dictionary<MonsterKind, Sprite> _monsterSprites =
            new System.Collections.Generic.Dictionary<MonsterKind, Sprite>();

        // Brings the drawn monsters, hit flashes, the swing ring and damage numbers in line with
        // the sim after a tick.
        void ShowCombat()
        {
            for (var c = 0; c < _world.Camps.Count; c++)
            {
                var camp = _world.Camps[c];
                for (var i = 0; i < camp.Monsters.Count; i++)
                {
                    var m = camp.Monsters[i];
                    if (!_monsterViews.TryGetValue(m, out var view))
                    {
                        view = new MonsterView
                        {
                            Renderer = CreateMonster(m),
                            Telegraph = m.Stats.Charges ? CreateTelegraph() : null,
                        };
                        _monsterViews.Add(m, view);
                    }

                    var go = view.Renderer.gameObject;
                    if (view.Telegraph != null)
                        ShowTelegraph(view.Telegraph, m);
                    if (!m.Alive)
                    {
                        if (go.activeSelf)
                            go.SetActive(false);
                        continue;
                    }

                    if (!go.activeSelf)
                        go.SetActive(true);
                    // Just under the hero, so he draws on top where they overlap.
                    var at = new Vector3(m.Position.X, FloorHeight + 0.005f, m.Position.Y);
                    // Face the way it is moving (or, winding up, the way it is about to); keep
                    // facing while standing.
                    var dx = m.Charge == ChargePhase.WindUp ? m.ChargeDirection.X : at.x - view.Last.x;
                    if (Mathf.Abs(dx) > 0.001f)
                        view.Renderer.flipX = dx < 0f;
                    view.Last = at;
                    go.transform.position = at;
                    view.Renderer.color =
                        !_world.LaneOpen(camp.Objective) ? WardTint :
                        m.SinceHurt < HitFlashTime ? HitTint :
                        m.Charge == ChargePhase.WindUp ? Color.Lerp(Color.white, WindUpTint, 0.5f + 0.5f * Mathf.Sin(Time.time * 30f)) :
                        m.Charge == ChargePhase.Recover ? SpentTint :
                        Color.white;
                }
            }

            for (var c = 0; c < _world.Camps.Count; c++)
                ShowLair(_world.Camps[c]);

            _heroRenderer.enabled = !_world.HeroDead;
            _heroRenderer.color = _world.SinceHurt < HitFlashTime ? HitTint : Color.white;

            // The swing: a ring at the attack radius, flaring out and fading.
            var swing = _world.SinceSwing;
            _swingRing.enabled = swing < SwingRingTime && !_world.HeroDead;
            if (_swingRing.enabled)
            {
                var t = swing / SwingRingTime;
                var r = Balance.HeroAttackRadius * Mathf.Lerp(0.75f, 1f, t);
                _swingRing.transform.position = new Vector3(_world.Hero.X, FloorHeight + 0.02f, _world.Hero.Y);
                _swingRing.transform.localScale = new Vector3(r, r, 1f);
                _swingRing.color = new Color(1f, 0.95f, 0.8f, 1f - t);
            }

            // Damage numbers: white on monsters, red on the hero.
            for (var i = 0; i < _frameHits.Count; i++)
            {
                var hit = _frameHits[i];
                // A little sideways scatter, so blows landing together do not print on one spot.
                var jitter = UnityEngine.Random.Range(-0.5f, 0.5f);
                AddFloating(new Vector3(hit.At.X + jitter, FloorHeight, hit.At.Y),
                    hit.Warded ? "Immune" : Mathf.RoundToInt(hit.Amount).ToString(),
                    hit.Warded ? WardTint :
                    hit.OnHero ? new Color(1f, 0.4f, 0.35f) :
                    hit.OnMinion ? new Color(1f, 0.62f, 0.3f) :
                    hit.ByMinion ? new Color(0.72f, 0.85f, 1f) :
                    Color.white,
                    HitSize(hit));
            }
        }

        SpriteRenderer CreateMonster(Monster m)
        {
            if (!_monsterSprites.TryGetValue(m.Kind, out var sprite))
            {
                // The sprite reads a little larger than the body it collides with.
                var size = m.Stats.Half * 2f * 1.6f;
                sprite = m.Kind switch
                {
                    MonsterKind.Bristleboar => PixelSprite(BoarPixels.CreateArgb(), BoarPixels.Width, BoarPixels.Height, size),
                    MonsterKind.MossbackTroll => PixelSprite(TrollPixels.CreateArgb(), TrollPixels.Width, TrollPixels.Height, size),
                    _ => PixelSprite(WolfPixels.CreateArgb(), WolfPixels.Width, WolfPixels.Height, size),
                };
                _monsterSprites.Add(m.Kind, sprite);
            }

            var go = new GameObject(m.Stats.Name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat, facing the camera
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            // Unlit like the hero, so its eyes show in the dark.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        readonly System.Collections.Generic.Dictionary<Camp, SpriteRenderer> _lairViews =
            new System.Collections.Generic.Dictionary<Camp, SpriteRenderer>();
        Sprite _lairSprite;
        Sprite _razedSprite;

        // A lair: its mound sprite, flashing when struck and blue while warded, swapped for
        // rubble once razed.
        void ShowLair(Camp camp)
        {
            var lair = camp.Lair;
            if (!_lairViews.TryGetValue(camp, out var renderer))
            {
                var size = lair.Half * 2f * 1.25f;
                _lairSprite ??= PixelSprite(LairPixels.CreateArgb(false), LairPixels.Width, LairPixels.Height, size);
                _razedSprite ??= PixelSprite(LairPixels.CreateArgb(true), LairPixels.Width, LairPixels.Height, size);
                var go = new GameObject(camp.Name + " lair");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                // Under the monsters, which draw just above it.
                go.transform.position = new Vector3(lair.Position.X, FloorHeight + 0.003f, lair.Position.Y);
                renderer = go.AddComponent<SpriteRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _lairViews.Add(camp, renderer);
            }

            renderer.sprite = lair.Destroyed ? _razedSprite : _lairSprite;
            renderer.color =
                lair.Destroyed ? new Color(0.7f, 0.7f, 0.7f) :
                !_world.LaneOpen(camp.Objective) ? WardTint :
                lair.SinceHurt < HitFlashTime ? HitTint :
                Color.white;
        }

        SpriteRenderer CreateTelegraph()
        {
            var go = new GameObject("Charge telegraph");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = FlameSprite(); // the shared white unit square
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        // While a charger winds up: a translucent red strip along its line, its full run long and
        // its body wide, so the hero can see exactly where not to stand. It firms up as the
        // wind-up runs out.
        void ShowTelegraph(SpriteRenderer strip, Monster m)
        {
            strip.enabled = m.Alive && m.Charge == ChargePhase.WindUp;
            if (!strip.enabled)
                return;
            var s = m.Stats;
            var dir = m.ChargeDirection;
            var length = s.ChargeDistance;
            var mid = m.Position + dir * (length * 0.5f);
            strip.transform.position = new Vector3(mid.X, FloorHeight + 0.015f, mid.Y);
            // Flat on the ground, then turned to the charge line. Unity's yaw runs clockwise seen
            // from above, the sim's angles anticlockwise.
            var yaw = -Mathf.Atan2(dir.Y, dir.X) * Mathf.Rad2Deg;
            strip.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
            strip.transform.localScale = new Vector3(length, s.Half * 2f, 1f);
            strip.color = new Color(1f, 0.2f, 0.15f, Mathf.Lerp(0.2f, 0.45f, Mathf.PingPong(Time.time * 4f, 1f)));
        }

        Sprite PixelSprite(uint[] argb, int width, int height, float worldSize) =>
            Sprite.Create(
                CreateTexture(argb, width, height, TextureWrapMode.Clamp),
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                width / worldSize);

        // ---- The Gloam ----

        const float RuinHeight = 1.1f;
        static readonly Color SnuffedTint = new Color(0.55f, 0.55f, 0.62f);
        static readonly Color GloamTint = new Color(0.75f, 0.5f, 1f);

        SpriteRenderer _gloam;
        SpriteRenderer _slamRing;   // filled disc under it while a slam winds up
        SpriteRenderer _snuffRing;  // dark ring closing in while a snuff winds up
        SpriteRenderer _lungeStrip; // its line while a lunge winds up
        float _gloamLastX;

        void CreateGloam()
        {
            var g = _world.Gloam;
            var go = new GameObject("The Gloam");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _gloam = go.AddComponent<SpriteRenderer>();
            _gloam.sprite = PixelSprite(GloamPixels.CreateArgb(), GloamPixels.Width, GloamPixels.Height, g.Half * 2f * 1.7f);
            _gloam.shadowCastingMode = ShadowCastingMode.Off;
            _gloam.receiveShadows = false;
            _gloamLastX = g.Position.X;

            _slamRing = CreateDisc("Slam telegraph", filled: true);
            _snuffRing = CreateDisc("Snuff telegraph", filled: false);
            _lungeStrip = CreateTelegraph();
        }

        // A unit-radius circle sprite, flat on the ground: a soft-edged disc or a thick ring.
        SpriteRenderer CreateDisc(string name, bool filled)
        {
            const int size = 96;
            var argb = new uint[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                var a = filled
                    ? Mathf.Clamp01((1f - d) / 0.04f) * Mathf.Lerp(0.55f, 1f, d) // brighter towards the rim
                    : Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.1f);
                argb[y * size + x] = (uint)(Mathf.RoundToInt(a * 255f) << 24) | 0x00FFFFFFu;
            }

            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PixelSprite(argb, size, size, 2f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        void ShowGloam()
        {
            var g = _world.Gloam;
            _gloam.enabled = g.Alive;
            var at = new Vector3(g.Position.X, FloorHeight + 0.006f, g.Position.Y);
            if (g.Alive)
            {
                var dx = g.Attack == GloamAttack.LungeWindUp ? g.LungeDirection.X : g.Position.X - _gloamLastX;
                if (Mathf.Abs(dx) > 0.001f)
                    _gloam.flipX = dx < 0f;
                _gloamLastX = g.Position.X;
                _gloam.transform.position = at;
                var winding = g.Attack is GloamAttack.Slam or GloamAttack.LungeWindUp or GloamAttack.Snuff;
                _gloam.color =
                    g.SinceHurt < HitFlashTime ? HitTint :
                    winding ? Color.Lerp(Color.white, g.Attack == GloamAttack.Snuff ? GloamTint : WindUpTint, 0.5f + 0.5f * Mathf.Sin(Time.time * 24f)) :
                    g.Attack == GloamAttack.LungeRecover ? SpentTint :
                    g.Enraged ? new Color(1f, 0.75f, 0.8f) :
                    Color.white;
            }

            // Slam: a red disc the size of the blow, firming up as it comes.
            _slamRing.enabled = g.Alive && g.Attack == GloamAttack.Slam;
            if (_slamRing.enabled)
            {
                var full = Balance.GloamSlamWindUp * (g.Enraged ? Balance.GloamEnragedPace : 1f);
                var t = 1f - Mathf.Clamp01(g.AttackTimer / full);
                var r = Balance.GloamSlamRadius;
                _slamRing.transform.position = new Vector3(g.Position.X, FloorHeight + 0.014f, g.Position.Y);
                _slamRing.transform.localScale = new Vector3(r, r, 1f);
                _slamRing.color = new Color(1f, 0.2f, 0.15f, Mathf.Lerp(0.18f, 0.5f, t));
            }

            // Snuff: a violet ring at its full reach, a second one closing in on the Gloam as the
            // dark is drawn in. Out of the ring before they meet, and the light stays.
            _snuffRing.enabled = g.Alive && g.Attack == GloamAttack.Snuff;
            if (_snuffRing.enabled)
            {
                var t = 1f - Mathf.Clamp01(g.AttackTimer / Balance.GloamSnuffWindUp);
                var r = Balance.GloamSnuffRadius * Mathf.Lerp(1f, 0.1f, t * t);
                _snuffRing.transform.position = new Vector3(g.Position.X, FloorHeight + 0.016f, g.Position.Y);
                _snuffRing.transform.localScale = new Vector3(r, r, 1f);
                _snuffRing.color = new Color(0.6f, 0.35f, 1f, Mathf.Lerp(0.5f, 0.95f, t));
                // The fixed outer edge, faint, so the hero can see how far to run.
                DrawSnuffEdge(g);
            }
            else if (_snuffEdge != null)
            {
                _snuffEdge.enabled = false;
            }

            // Lunge: a strip along its line, its body wide, as the boars show their charge.
            _lungeStrip.enabled = g.Alive && g.Attack == GloamAttack.LungeWindUp;
            if (_lungeStrip.enabled)
            {
                var dir = g.LungeDirection;
                var length = Balance.GloamLungeDistance;
                var mid = g.Position + dir * (length * 0.5f);
                _lungeStrip.transform.position = new Vector3(mid.X, FloorHeight + 0.015f, mid.Y);
                var yaw = -Mathf.Atan2(dir.Y, dir.X) * Mathf.Rad2Deg;
                _lungeStrip.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
                _lungeStrip.transform.localScale = new Vector3(length, g.Half * 2f, 1f);
                _lungeStrip.color = new Color(1f, 0.2f, 0.15f, Mathf.Lerp(0.2f, 0.45f, Mathf.PingPong(Time.time * 4f, 1f)));
            }
        }

        SpriteRenderer _snuffEdge;

        void DrawSnuffEdge(Gloam g)
        {
            _snuffEdge ??= CreateDisc("Snuff reach", filled: false);
            _snuffEdge.enabled = true;
            var r = Balance.GloamSnuffRadius;
            _snuffEdge.transform.position = new Vector3(g.Position.X, FloorHeight + 0.015f, g.Position.Y);
            _snuffEdge.transform.localScale = new Vector3(r, r, 1f);
            _snuffEdge.color = new Color(0.6f, 0.35f, 1f, 0.3f);
        }

        // While the Gloam fights: its name and a wide health bar under the stockpile. Returns the
        // bottom edge of whatever it drew, for what must sit below it.
        float DrawGloamHealth(float top)
        {
            var g = _world.Gloam;
            if (!g.Alive || g.State != GloamState.Fight)
                return top;
            var w = Mathf.Min(Screen.width - 40f, Screen.width * 0.5f);
            var h = Mathf.Max(10f, Screen.height / 60f);
            var labelH = LineHeight(_labelStyle);
            var x = (Screen.width - w) * 0.5f;
            ShadowedLabel(new Rect(x, top + 6f, w, labelH), g.Enraged ? "The Gloam (enraged)" : "The Gloam", GloamTint);
            Bar(new Rect(x, top + 8f + labelH, w, h), g.Health / g.MaxHealth, new Color(0.6f, 0.3f, 0.9f));
            return top + 14f + labelH + h;
        }

        // The throne: a flat, unlit pixel sprite over its solid box, so it reads in the dark.
        void CreateThrone()
        {
            var box = CastleWorld.Throne;
            var go = new GameObject("Throne");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(box.CenterX, FloorHeight + 0.003f, box.CenterY);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PixelSprite(ThronePixels.CreateArgb(), ThronePixels.Width, ThronePixels.Height, box.W);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // A thin white ring one unit in radius, scaled to the attack radius and tinted per frame.
        SpriteRenderer CreateSwingRing()
        {
            const int size = 64;
            var argb = new uint[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                // Soft-edged band just inside the rim.
                var a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.92f) / 0.08f);
                argb[y * size + x] = (uint)(Mathf.RoundToInt(a * 255f) << 24) | 0x00FFFFFFu;
            }

            var go = new GameObject("Swing ring");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PixelSprite(argb, size, size, 2f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        // A wild spot gives off its own cold light -- moonstone's blue, ghostcap's sickly green -- so
        // it shows as a pool of colour out in the dark wilds, no torch needed.
        void CreateWildGlow(Objective spot)
        {
            var go = new GameObject(spot.Name + " glow");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(spot.Center.X, TorchHeight + 1f, spot.Center.Y);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = CastleWorld.WildSpotSize * 0.85f;
            light.intensity = 1.6f;
            light.color = ResourceColor(spot.Resource);
            light.shadows = LightShadows.None;
        }

        // A torch: a dark post, a bright flame on top, and a warm point light at flame height. The
        // light casts shadows -- that is what stops it reaching through a wall into the next room.
        // The post and flame cast none, or the torch would throw a dark streak across its own light.
        // Snuffed torches go dark: flame hidden, light off.
        SpriteRenderer[] _torchFlames;
        Light[] _torchLights;
        float[] _torchPhase;
        float[] _torchPace;

        void CreateTorch(Vec2 at, string name, int index)
        {
            const float post = 0.25f;
            const float flame = 0.3f;
            CreateBlock(new Aabb(at.X - post * 0.5f, at.Y - post * 0.5f, post, post),
                0f, TorchHeight, new Color(0.27f, 0.2f, 0.13f), name + " post", castsShadow: false);
            // The flame is a flat sprite, like the hero: the default sprite material is unlit, so it
            // glows at night. A lit cube came out black -- its own light sits level with its top
            // face -- and the Standard shader's emission variant can be stripped from builds.
            var flameGo = new GameObject(name + " flame");
            flameGo.transform.SetParent(transform, false);
            flameGo.transform.position = new Vector3(at.X, TorchHeight + flame, at.Y);
            flameGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat, facing the camera
            var flameRenderer = flameGo.AddComponent<SpriteRenderer>();
            _torchFlameSprite ??= PixelSprite(FlamePixels.CreateArgb(), FlamePixels.Width, FlamePixels.Height, flame * 1.5f);
            flameRenderer.sprite = _torchFlameSprite;
            flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
            flameRenderer.receiveShadows = false;
            _torchFlames[index] = flameRenderer;

            var go = new GameObject(name + " light");
            go.transform.SetParent(transform, false);
            // Sim Y maps onto world Z, as for everything else here.
            go.transform.position = new Vector3(at.X, TorchHeight + 0.3f, at.Y);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = CastleWorld.TorchRange;
            light.color = TorchColor;
            // The only real light in the scene; everything else is the ambient floor.
            light.intensity = CastleWorld.TorchIntensity;
            // Shadows keep a torch's light on its own side of a wall, and they are most of what
            // the torches cost: each renders six shadow faces a frame. A torch with nothing in
            // reach to cast one (the lane torches out on open ground) does without; the rest use
            // small maps, still finer at a wall's distance than the art's own pixels.
            light.shadows = CasterInReach(at, CastleWorld.TorchRange) ? LightShadows.Hard : LightShadows.None;
            light.shadowCustomResolution = TorchShadowResolution;
            _torchLights[index] = light;
        }

        // Shadow cube size for torches (the quality setting gives 512, which cost the keep a
        // quarter of its frame rate for no visible gain).
        const int TorchShadowResolution = 256;

        // Whether a wall, ruin or prop -- everything that casts a shadow -- lies within range of at.
        bool CasterInReach(Vec2 at, float range)
        {
            bool Near(Aabb b)
            {
                var dx = Mathf.Max(b.Left - at.X, 0f, at.X - b.Right);
                var dy = Mathf.Max(b.Bottom - at.Y, 0f, at.Y - b.Top);
                return dx * dx + dy * dy < range * range;
            }

            for (var i = 0; i < _world.Walls.Count; i++)
            {
                if (Near(_world.Walls[i]))
                    return true;
            }

            for (var i = 0; i < _world.Ruins.Count; i++)
            {
                if (Near(_world.Ruins[i]))
                    return true;
            }

            for (var i = 0; i < _world.Props.Count; i++)
            {
                if (Near(_world.Props[i].Box))
                    return true;
            }

            return false;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
                ToggleMute();
            if (Input.GetKeyDown(KeyCode.F11))
                ToggleFullscreen();
            TickBenchmark();

            // The Gloam slain: a few seconds of the world going on (its toast, the braziers coming
            // back) and then the victory screen, with the world held still behind it.
            if (!_victory && _world.WonAt is float wonAt && _world.GameTime - wonAt >= VictoryDelay)
            {
                _victory = true;
                _victoryShownAt = Time.unscaledTime;
                _menuOpen = false;
                Time.timeScale = 1f;
                Play(SoundKind.Victory);
            }

            if (_victory)
            {
                TickMusic();
                if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return))
                    Restart();
                else if (Input.GetKeyDown(KeyCode.Escape))
                    Quit();
                return;
            }

            var x = 0f;
            var y = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKeyDown(KeyCode.B))
                _world.StartRecall();
            // The upgrade menu: E beside the throne opens it; Esc, E or walking away closes it.
            // While it is open the hero stands still and the number keys buy.
            if (_menuOpen && (!_world.HeroAtThrone || Input.GetKeyDown(KeyCode.E)))
            {
                _menuOpen = false;
                Play(SoundKind.MenuOpen, pitch: 0.8f);
            }
            else if (!_menuOpen && _world.HeroAtThrone && Input.GetKeyDown(KeyCode.E))
            {
                _menuOpen = true;
                Play(SoundKind.MenuOpen);
            }
            if (_menuOpen)
            {
                if (Input.GetKeyDown(KeyCode.Tab))
                {
                    _menuTab = (_menuTab + 1) % MenuTabs.Length;
                    Play(SoundKind.MenuOpen, volume: 0.6f, pitch: 1.25f);
                }
                var tab = MenuTabs[_menuTab];
                for (var i = 0; i < tab.Count; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    {
                        if (tab.Formations != null)
                            ResearchOrChoose(tab.Formations[i]);
                        else
                            Buy(tab.Rows[i]);
                    }
                }
                x = 0f;
                y = 0f;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_menuOpen)
                    _menuOpen = false;
                else
                    Quit();
            }

            // Debug keys, for getting through testing quickly.
            if (Input.GetKeyDown(KeyCode.F1))
                _world.Stockpile.AddAll(Balance.DebugResourceGrant);
            if (Input.GetKeyDown(KeyCode.F2))
                _world.Invulnerable = !_world.Invulnerable;
            if (Input.GetKeyDown(KeyCode.F4))
                // 1x, 2x, 4x, 8x, 16x, back to 1x. Time.timeScale scales deltaTime, so the sim, the
                // camera and every timer here speed up together.
                Time.timeScale = Time.timeScale >= MaxSpeed ? 1f : Time.timeScale * 2f;
            if (Input.GetKeyDown(KeyCode.F3))
                Time.timeScale = 1f;
            if (Input.GetKeyDown(KeyCode.F5))
                _world.DebugSlayGloam();

            var before = _world.Hero;
            var move = new Vec2(x, y);
            var gather = !_menuOpen && Input.GetKey(KeyCode.E);
            var attack = !_menuOpen && Input.GetKey(KeyCode.Space);
            // The frame's time in steps of at most MaxStep, so a sped-up frame plays the same as
            // many ordinary ones: one 16x frame is a quarter second of game, in which a charging
            // boar would otherwise cover 5 m in one leap -- through the hero, or a wall.
            _frameHits.Clear();
            _frameGains.Clear();
            var toastsBefore = _toasts.Count;
            for (var left = Time.deltaTime; left > 0f; left -= MaxStep)
            {
                _world.Tick(Mathf.Min(left, MaxStep), move, gather, attack);
                _frameHits.AddRange(_world.Hits);
                _frameGains.AddRange(_world.Gains);
                for (var i = 0; i < _world.Announcements.Count; i++)
                    _toasts.Add(new Toast { Text = _world.Announcements[i], Born = Time.unscaledTime });
            }

            NoteGathered();
            ShowCombat();
            ShowMinions();
            ShowGloam();
            HearFrame(before, _toasts.Count > toastsBefore);
            TickMusic();
            for (var i = 0; i < _torchLights.Length; i++)
            {
                var lit = _world.TorchLit(i);
                _torchLights[i].enabled = lit;
                _torchFlames[i].enabled = lit;
                if (!lit)
                    continue;
                // Flicker: the flame stretching and the light breathing with it. Each torch has its
                // own place in the noise and its own pace -- sharing a pace, they all crossed the
                // noise's lattice (where it always reads 0.5) on the same frames and pulsed as one --
                // and a faster second layer roughens it.
                var t = Time.time * _torchPace[i] + _torchPhase[i];
                var flicker = 0.7f * Mathf.PerlinNoise(t, i * 1.37f) + 0.3f * Mathf.PerlinNoise(t * 2.3f + 17f, i * 2.91f);
                _torchLights[i].intensity = CastleWorld.TorchIntensity * (0.88f + 0.24f * flicker);
                _torchFlames[i].transform.localScale = new Vector3(1f, 0.82f + 0.36f * flicker, 1f);
            }

            // Smothered by the Gloam's snuff: the hero's light all but goes out, then creeps back
            // over its last second.
            _heroLightComponent ??= _heroLight.GetComponent<Light>();
            var smother = Mathf.Clamp01(_world.HeroLightOut);
            _heroLightComponent.intensity = Mathf.Lerp(HeroLightIntensity, HeroLightIntensity * 0.08f, smother);

            // A jump no run could make -- a recall or respawn landing -- cuts the camera straight
            // to the hero instead of easing it across half the map.
            if ((_world.Hero - before).Length > CastleWorld.Speed * Time.deltaTime + 5f)
                _follow = new CameraFollow(_world.Bounds, _world.Hero);
            // Sim stays 2D (X, Y); the view maps sim Y onto world Z, sim X onto world X,
            // and reserves world Y for height so a top-down camera can see 3D depth/shadows.
            _hero.position = new Vector3(_world.Hero.X, FloorHeight + 0.01f, _world.Hero.Y);
            _heroLight.position = new Vector3(_world.Hero.X, HeroLightHeight, _world.Hero.Y);

            // orthographicSize is the HALF height, so the visible height is twice it.
            var viewHeight = _camera.orthographicSize * 2f;
            _follow.Update(_world.Hero, viewHeight * _camera.aspect, viewHeight, Time.deltaTime);
            _camera.transform.position =
                new Vector3(_follow.Center.X, CameraHeight, _follow.Center.Y);
        }

        // Resource colours: the HUD swatches, the gather bar and the floating "+1" text.
        static Color ResourceColor(ResourceKind kind) => kind switch
        {
            ResourceKind.Wood => new Color(0.78f, 0.55f, 0.3f),
            ResourceKind.Stone => new Color(0.78f, 0.78f, 0.8f),
            ResourceKind.Iron => new Color(0.85f, 0.45f, 0.35f),
            ResourceKind.Moonstone => new Color(0.62f, 0.78f, 1f),
            ResourceKind.Ghostcap => new Color(0.66f, 0.95f, 0.72f),
            _ => new Color(1f, 0.82f, 0.3f),
        };

        static readonly ResourceKind[] AllResources =
            (ResourceKind[])System.Enum.GetValues(typeof(ResourceKind));

        // A "+1 Wood" rising off the hero, one per gain in the stockpile.
        struct FloatingText
        {
            public Vector3 At;
            public string Text;
            public Color Color;
            public float Born;
            public float Size;
        }

        GUIStyle _floatStyle;

        const float FloatingTextLife = 1.2f;
        readonly System.Collections.Generic.List<FloatingText> _floating = new System.Collections.Generic.List<FloatingText>();

        // "+1 Wood" over whoever gathered it, the hero or a minion at its objective.
        void NoteGathered()
        {
            for (var i = 0; i < _frameGains.Count; i++)
            {
                var g = _frameGains[i];
                // Lifted towards white: the plain resource colour vanishes over its own ground.
                AddFloating(new Vector3(g.At.X, FloorHeight, g.At.Y),
                    "+" + g.Amount + " " + g.Kind, Color.Lerp(ResourceColor(g.Kind), Color.white, 0.45f));
            }
        }

        void AddFloating(Vector3 at, string text, Color color, float size = 1f) =>
            _floating.Add(new FloatingText { At = at, Text = text, Color = color, Born = Time.time, Size = size });

        // Bigger blows print bigger; minions' many small ones smaller, so the hero's own stand out.
        static float HitSize(Hit hit) =>
            hit.Warded ? 0.9f :
            hit.OnMinion || hit.ByMinion ? 0.8f :
            0.95f + Mathf.Clamp(hit.Amount / 50f, 0f, 0.9f);

        // Application.Quit is ignored inside the Editor, so there it stops Play mode instead --
        // Escape then behaves the same whether testing in the Editor or the built player.
        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void EnsureCamera()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var go = new GameObject("Main Camera");
                _camera = go.AddComponent<Camera>();
            }

            _camera.orthographic = true;
            _camera.orthographicSize = 12f;
            // Start on the hero so the follow camera has nothing to catch up on frame one.
            _camera.transform.position = new Vector3(_follow.Center.X, CameraHeight, _follow.Center.Y);
            _camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // straight down
            _camera.backgroundColor = Color.black;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 60f;
        }

        // Night: no sun, no moon, and nothing from the sky -- the Standard shader would otherwise
        // pick up ambient and reflected light from the scene's default skybox and lift everything
        // towards daylight. What replaces it is a flat floor of CastleWorld.AmbientLight in the
        // torch colour, so ground the torches never reach stays walkable instead of going black.
        static void EnsureNight()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = TorchColor * CastleWorld.AmbientLight;
            RenderSettings.reflectionIntensity = 0f;
        }

        Texture2D SurfaceTexture(SurfaceKind kind)
        {
            _surfaceTextures ??= new Texture2D[System.Enum.GetValues(typeof(SurfaceKind)).Length];
            var i = (int)kind;
            if (_surfaceTextures[i] == null)
                _surfaceTextures[i] = CreateTexture(
                    SurfacePixels.CreateArgb(kind),
                    SurfacePixels.Size,
                    SurfacePixels.Size,
                    TextureWrapMode.Repeat);
            return _surfaceTextures[i];
        }

        // Ground is cut into chunks of at most this many units a side. Forward rendering draws an
        // object once more for every light touching its bounds, so one map-sized grass slab would
        // be redrawn whole for every torch on the map; chunks only pay for the lights near them.
        static readonly float GroundChunk = BenchArg("-bench-chunk", 16f);

        // One flat, upward-facing quad per chunk, its UVs taken straight from world position so
        // the tile runs seamlessly across chunk and patch boundaries alike.
        void CreateGround(Aabb box, float topY, SurfaceKind kind, string name)
        {
            _groundMaterials ??= new Material[System.Enum.GetValues(typeof(SurfaceKind)).Length];
            var material = _groundMaterials[(int)kind];
            if (material == null)
            {
                _blockMaterial ??= Resources.Load<Material>("BlockMaterial");
                // White tint lets the texture's own colours through unchanged.
                material = new Material(_blockMaterial) { color = Color.white, mainTexture = SurfaceTexture(kind) };
                _groundMaterials[(int)kind] = material;
            }

            for (var y0 = box.Bottom; y0 < box.Top - 0.001f; y0 += GroundChunk)
            for (var x0 = box.Left; x0 < box.Right - 0.001f; x0 += GroundChunk)
            {
                var x1 = Mathf.Min(x0 + GroundChunk, box.Right);
                var y1 = Mathf.Min(y0 + GroundChunk, box.Top);
                var go = new GameObject(name);
                go.transform.SetParent(transform, false);
                var mesh = new Mesh
                {
                    vertices = new[]
                    {
                        new Vector3(x0, topY, y0), new Vector3(x0, topY, y1),
                        new Vector3(x1, topY, y1), new Vector3(x1, topY, y0),
                    },
                    uv = new[]
                    {
                        new Vector2(x0, y0) / SurfacePixels.WorldSize, new Vector2(x0, y1) / SurfacePixels.WorldSize,
                        new Vector2(x1, y1) / SurfacePixels.WorldSize, new Vector2(x1, y0) / SurfacePixels.WorldSize,
                    },
                    normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                    // Clockwise seen from above, the camera's side.
                    triangles = new[] { 0, 1, 2, 0, 2, 3 },
                };
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }

        // Scenery stand-ins until the art pass: plain tinted blocks. The camera looks straight down,
        // so height shows only as shadow, and every prop stays well under HeroLightHeight: a shadow
        // runs h * d / (lightHeight - h) beyond a prop d away, so anything at or above the light
        // throws one clean off the screen, and even 0.7 left slabs of shadow across the wilds. At 0.3
        // a tree 8 units away casts under 3, one beside him barely more than its own width.
        void CreateProp(Prop prop, string name)
        {
            Color color;
            float height;
            switch (prop.Kind)
            {
                case PropKind.Tree:
                    color = new Color(0.22f, 0.4f, 0.18f);
                    height = 0.3f;
                    break;
                case PropKind.Rock:
                    color = new Color(0.46f, 0.45f, 0.43f);
                    height = 0.22f;
                    break;
                case PropKind.IronOre:
                    color = new Color(0.45f, 0.24f, 0.18f);
                    height = 0.16f;
                    break;
                case PropKind.Moonstone:
                    color = new Color(0.62f, 0.76f, 1f);
                    height = 0.2f;
                    break;
                case PropKind.Ghostcap:
                    color = new Color(0.7f, 0.95f, 0.75f);
                    height = 0.12f;
                    break;
                default:
                    color = new Color(0.95f, 0.75f, 0.25f);
                    height = 0.14f;
                    break;
            }

            // Stand on the lowest ground patch, the grass, so height means height above the ground
            // around the prop; anything poking through a higher patch does so by under 0.05.
            var ground = FloorHeight - (_world.Surfaces.Count - 1) * SurfaceStep;
            _cutoutMaterial ??= Resources.Load<Material>("CutoutMaterial");
            if (_cutoutMaterial == null)
            {
                CreateBlock(prop.Box, ground, height, color, name, castsShadow: true);
                return;
            }

            // Its drawing, seen from above, on a flat quad held at the prop's height: lit by the
            // torches like the ground, and casting a shadow the shape of the drawing (the material
            // cuts out the transparent corners) rather than a square.
            var variant = (int)(Mathf.Abs(prop.Box.CenterX * 7.3f + prop.Box.CenterY * 3.1f)) % PropPixels.Variants;
            if (!_propMaterials.TryGetValue((prop.Kind, variant), out var material))
            {
                var texture = CreateTexture(PropPixels.CreateArgb(prop.Kind, variant), PropPixels.Size, PropPixels.Size, TextureWrapMode.Clamp);
                material = new Material(_cutoutMaterial) { mainTexture = texture };
                _propMaterials.Add((prop.Kind, variant), material);
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(prop.Box.CenterX, ground + height, prop.Box.CenterY);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat, facing up, like the sprites
            // A little larger than the box it blocks with, as the creatures' sprites are.
            go.transform.localScale = new Vector3(prop.Box.W * 1.2f, prop.Box.H * 1.2f, 1f);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        GUIStyle _distanceStyle;
        readonly System.Collections.Generic.Dictionary<ResourceKind, Texture2D> _resourceIcons =
            new System.Collections.Generic.Dictionary<ResourceKind, Texture2D>();

        // Side of an objective's badge on screen.
        static float BadgeSize => Mathf.Max(36f, Screen.height / 20f);

        // A resource's icon on a dark square, framed in the given colour, with a drop shadow.
        void DrawBadge(Rect box, ResourceKind kind, Color frame, Color tint)
        {
            GUI.DrawTexture(new Rect(box.x + 2f, box.y + 2f, box.width, box.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0f, 0f, 0f, 0.5f), 0f, 8f);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, frame, 0f, 8f);
            var inner = new Rect(box.x + 3f, box.y + 3f, box.width - 6f, box.height - 6f);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0.08f, 0.07f, 0.06f, 0.92f), 0f, 6f);
            var pad = box.width * 0.14f;
            GUI.DrawTexture(new Rect(inner.x + pad, inner.y + pad, inner.width - pad * 2f, inner.height - pad * 2f),
                ResourceIcon(kind), ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        }

        Texture2D ResourceIcon(ResourceKind kind)
        {
            if (!_resourceIcons.TryGetValue(kind, out var tex))
            {
                tex = CreateTexture(ResourceIconPixels.CreateArgb(kind), ResourceIconPixels.Size, ResourceIconPixels.Size, TextureWrapMode.Clamp);
                _resourceIcons.Add(kind, tex);
            }

            return tex;
        }

        // Objective badges, drawn over the world: the resource's icon, framed in the lane's state
        // colour. One on screen sits above its clearing; one off screen is pinned to the screen
        // edge in its direction with the distance to it, so every lane's end can be found from
        // anywhere.
        void OnGUI()
        {
            if (_world == null)
                return;
            // Never clipped: a box a little short for its text lets it run over rather than
            // shaving its tops and bottoms off. Styles copied from it keep that.
            _labelStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Max(14, Screen.height / 40),
                clipping = TextClipping.Overflow,
            };
            _distanceStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Max(12, Screen.height / 60),
            };
            // Sized every frame, so text follows the window into and out of fullscreen.
            _labelStyle.fontSize = Mathf.Max(14, Screen.height / 40);
            _distanceStyle.fontSize = Mathf.Max(12, Screen.height / 60);
            if (_smallStyle != null)
                _smallStyle.fontSize = Mathf.Max(12, Screen.height / 52);
            if (_victory)
            {
                DrawVictory();
                return;
            }

            var hudBottom = DrawStockpile();
            var hudTop = HeroHealthRect().y;

            const float margin = 60f;
            _placedLabels.Clear();
            for (var i = 0; i < _world.Objectives.Count; i++)
            {
                var o = _world.Objectives[i];
                var c = o.Center;
                // Anchored above the clearing's centre rather than on it: the centre is where the
                // hero stands to gather, right where the gather bar and prompt go. Six units up
                // stays inside the 24-unit-tall view while he stands there.
                var sp = _camera.WorldToScreenPoint(new Vector3(c.X, FloorHeight, c.Y + 6f));
                // GUI space runs top-down; screen space bottom-up.
                var gx = sp.x;
                var gy = Screen.height - sp.y;
                var onScreen = gx >= 0f && gx <= Screen.width && gy >= 0f && gy <= Screen.height;
                // A lane not yet open is marked locked, in the ward's blue; an open one with a camp
                // still standing is marked guarded, in a warning colour, until it is cleared.
                var locked = !_world.LaneOpen(i);
                var guarded = _world.GuardingCamp(i) != null;
                var secured = _world.Secured(i);
                // A badge with the resource's icon, framed in the lane's state colour. Off screen it
                // is pinned to the edge, with the distance under it.
                var badge = BadgeSize;
                var distanceH = onScreen ? 0f : _distanceStyle.fontSize * 1.4f;
                if (!onScreen)
                {
                    var half = badge * 0.5f + 10f;
                    gx = Mathf.Clamp(gx, half, Screen.width - half);
                    // Kept below the stockpile panel along the top edge and above the health bar
                    // along the bottom.
                    gy = Mathf.Clamp(gy, hudBottom + margin * 0.5f, hudTop - margin * 0.5f - distanceH);
                }

                var rect = new Rect(gx - badge * 0.5f, gy - badge * 0.5f, badge, badge + distanceH);
                // Two objectives pinned into the same corner would sit on top of each other;
                // step later ones towards the middle of the screen until they sit clear.
                var step = (gy < Screen.height * 0.5f ? 1f : -1f) * (rect.height + 6f);
                for (var tries = 0; tries < 4 && Overlaps(rect); tries++)
                    rect.y += step;
                // Lifted clear of the minimap in the bottom-right corner.
                var minimap = MinimapRect();
                if (rect.Overlaps(minimap))
                    rect.y = minimap.y - rect.height - 6f;
                _placedLabels.Add(rect);

                var frame = locked ? WardTint : guarded ? GuardedColor : secured ? MinionHealthColor : new Color(1f, 0.9f, 0.6f);
                var box = new Rect(rect.x, rect.y, badge, badge);
                // A locked lane's icon is dimmed under the ward's blue.
                DrawBadge(box, o.Resource, frame, locked ? new Color(0.55f, 0.65f, 0.95f, 0.6f) : Color.white);
                if (!onScreen)
                {
                    var distance = Mathf.RoundToInt((c - _world.Hero).Length) + "m";
                    var dr = new Rect(rect.x - 20f, box.yMax, badge + 40f, distanceH);
                    _distanceStyle.normal.textColor = Color.black;
                    GUI.Label(new Rect(dr.x + 1f, dr.y + 1f, dr.width, dr.height), distance, _distanceStyle);
                    _distanceStyle.normal.textColor = frame;
                    GUI.Label(dr, distance, _distanceStyle);
                }
            }

            // Wild spots: a badge over each one on screen, framed red while its trolls stand. They
            // are not pinned to the screen edge -- the wilds are there to be explored -- but the
            // minimap shows them.
            for (var i = 0; i < _world.WildSpots.Count; i++)
            {
                var spot = _world.WildSpots[i];
                var sp = _camera.WorldToScreenPoint(new Vector3(spot.Center.X, FloorHeight, spot.Center.Y + 5f));
                var gx = sp.x;
                var gy = Screen.height - sp.y;
                if (gx < 0f || gx > Screen.width || gy < 0f || gy > Screen.height)
                    continue;
                var frame = _world.WildGuard(i) != null ? GuardedColor : new Color(1f, 0.9f, 0.6f);
                DrawBadge(new Rect(gx - BadgeSize * 0.5f, gy - BadgeSize * 0.5f, BadgeSize, BadgeSize), spot.Resource, frame, Color.white);
            }

            // Channels: a bar filling just below the hero. Recall wins if both could show.
            var inClearing = _world.HeroObjective;
            var inWild = _world.HeroWild;
            if (_world.Recall is float recall)
            {
                DrawHeroBar(recall / CastleWorld.RecallTime, new Color(0.45f, 0.75f, 1f), "Recalling");
            }
            else if (_world.GatherFraction is float fraction && (inClearing >= 0 || inWild >= 0))
            {
                var kind = inClearing >= 0 ? _world.Objectives[inClearing].Resource : _world.WildSpots[inWild].Resource;
                DrawHeroBar(fraction, ResourceColor(kind), "Gathering " + kind);
            }
            else if (inWild >= 0)
            {
                // Out in the wilds: only the spot's own troll camp stands in the way.
                var kind = _world.WildSpots[inWild].Resource;
                var guard = _world.WildGuard(inWild);
                if (guard != null)
                    DrawHeroText("Defeat the " + guard.Name + " to gather " + kind, GuardedColor);
                else
                    DrawHeroText("Hold E to gather " + kind, new Color(1f, 0.9f, 0.6f));
            }
            else if (inClearing >= 0)
            {
                // Standing in a clearing but not gathering: say how, or what is in the way.
                var kind = _world.Objectives[inClearing].Resource;
                if (!_world.LaneOpen(inClearing))
                    // Lanes open in order, so the one before this is the one to go and clear.
                    DrawHeroText("Locked: clear the " + _world.Objectives[inClearing - 1].Name + " lane first", WardTint);
                else if (_world.GuardingCamp(inClearing) != null)
                    DrawHeroText("Defeat the " + GuardNames(inClearing) + " to gather " + kind, GuardedColor);
                else
                    DrawHeroText("Hold E to gather " + kind, new Color(1f, 0.9f, 0.6f));

                // Reached before the lane's den was ever beaten: this visit does not count.
                if (_world.LaneOpen(inClearing) && !_world.Discovered(inClearing) && !_world.CanDiscover(inClearing))
                {
                    var den = _world.HalfwayCamp(inClearing);
                    if (den != null)
                        DrawHeroText("Defeat the " + den.Name + ", then come back to send minions here", MinionColor, 1);
                }
            }

            DrawMonsterHealth();
            DrawLairs();
            DrawMinions();
            DrawMinimap();
            DrawFloatingText();
            DrawToasts(DrawGloamHealth(hudBottom));
            DrawHeroHealth();
            if (_world.HeroDead)
                DrawDeath();
            if (_menuOpen)
                DrawUpgradeMenu();
            else if (_world.HeroAtThrone)
                DrawHeroText("Press E for upgrades", new Color(1f, 0.85f, 0.45f));

            // Controls, bottom-left: the game's keys, then the debug keys beneath, across the whole
            // width and wrapping if even that is too narrow. Sized every frame, so it follows the
            // window into and out of fullscreen.
            _hintStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.LowerLeft,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.9f, 0.7f, 0.75f) },
            };
            _hintStyle.fontSize = Mathf.Max(12, Screen.height / 55);
            var hintWidth = Screen.width - 24f;
            var hint = new GUIContent(ControlsHint);
            var hintHeight = _hintStyle.CalcHeight(hint, hintWidth);
            GUI.Label(new Rect(12f, Screen.height - 10f - hintHeight, hintWidth, hintHeight), hint, _hintStyle);
        }

        const string ControlsHint =
            "WASD move    Space attack    E gather / upgrades at the throne    B recall to castle    M mute    F11 fullscreen    Esc quit\n" +
            "debug:    F1 +100 all    F2 invulnerable    F3 normal speed    F4 faster    F5 slay the Gloam";

        // Every camp still standing on an objective's lane, nearest the objective first -- the one
        // in the hero's face when he stands there -- joined as "A and B".
        string GuardNames(int objective)
        {
            var at = _world.Objectives[objective].Center;
            var standing = new System.Collections.Generic.List<Camp>();
            for (var i = 0; i < _world.Camps.Count; i++)
            {
                var camp = _world.Camps[i];
                if (camp.Objective == objective && !camp.Cleared)
                    standing.Add(camp);
            }

            standing.Sort((a, b) => (a.Center - at).Length.CompareTo((b.Center - at).Length));
            var names = new string[standing.Count];
            for (var i = 0; i < names.Length; i++)
                names[i] = standing[i].Name;
            return string.Join(" and the ", names);
        }

        bool _menuOpen;
        GUIStyle _menuStyle;
        GUIStyle _menuTitleStyle;

        // The throne room's upgrade menu: one row per upgrade with its level, what the next one
        // does, its price (red where the stockpile falls short) and a Buy button.
        // The menu's tabs, each with its rows in key order from 1. Tab (or clicking a heading)
        // switches between them.
        sealed class MenuTab
        {
            public string Title;
            public string Note;
            public UpgradeKind[] Rows;

            /// <summary>Set on the formations tab, in place of Rows.</summary>
            public Formation[] Formations;

            public int Count => Formations?.Length ?? Rows.Length;
        }

        static readonly MenuTab[] MenuTabs =
        {
            new MenuTab
            {
                Title = "Minions",
                Note = "Only waves sent after a purchase carry it.",
                Rows = new[] { UpgradeKind.Weapons, UpgradeKind.Armour, UpgradeKind.Mining, UpgradeKind.Lights, UpgradeKind.WaveSize },
            },
            new MenuTab
            {
                Title = "Hero",
                Note = "Works at once.",
                Rows = new[] { UpgradeKind.HeroSword, UpgradeKind.HeroArmour },
            },
            new MenuTab
            {
                Title = "Formations",
                Note = "Research once, then choose one. Only waves sent after carry it.",
                Formations = new[] { Formation.Line, Formation.Wedge, Formation.Ring },
            },
        };

        // A researched formation is chosen; an unresearched one is researched, if affordable.
        void ResearchOrChoose(Formation f)
        {
            var done = _world.Researched(f) ? _world.Choose(f) : _world.Research(f);
            Play(done ? SoundKind.Upgrade : SoundKind.Denied);
        }

        void Buy(UpgradeKind kind) => Play(_world.Buy(kind) ? SoundKind.Upgrade : SoundKind.Denied);

        static string FormationEffect(Formation f) => f switch
        {
            Formation.Wedge => "A V, bearers inside it; hits " + ((Balance.WedgeDamageBonus - 1f) * 100f).ToString("0") + "% harder",
            Formation.Ring => "A ring round the bearers; they take " + (Balance.RingBearerArmour * 100f).ToString("0") + "% of every blow",
            _ => "Single file, bearers in the middle",
        };

        void FormationRow(Rect r, Formation f, string key)
        {
            var researched = _world.Researched(f);
            var chosen = _world.ChosenFormation == f;
            var text = "<b>[" + key + "] " + f + "</b>   <color=#c8b898>" + FormationEffect(f) + "</color>";
            if (chosen)
            {
                text += "\n<color=#80e080>In use</color>";
            }
            else if (!researched)
            {
                text += "\n<color=#c8b898>Research:</color> ";
                foreach (var c in Balance.FormationCost(f))
                {
                    var hex = _world.Stockpile[c.Kind] >= c.Amount ? "#f0e0c0" : "#ff7060";
                    text += "<color=" + hex + ">" + c.Amount + " " + c.Kind + "</color>   ";
                }
            }

            GUI.Label(new Rect(r.x, r.y, r.width - 110f, r.height), text, _menuStyle);
            GUI.enabled = researched ? !chosen : _world.CanResearch(f);
            var button = chosen ? "In use" : researched ? "Choose" : "Research";
            if (GUI.Button(new Rect(r.xMax - 100f, r.y + r.height * 0.2f, 100f, r.height * 0.6f), button))
                ResearchOrChoose(f);
            GUI.enabled = true;
        }

        int _menuTab;
        GUIStyle _tabStyle;

        static string UpgradeName(UpgradeKind kind) => kind switch
        {
            UpgradeKind.Weapons => "Minion weapons",
            UpgradeKind.Armour => "Minion armour",
            UpgradeKind.Mining => "Faster mining",
            UpgradeKind.Lights => "Extra lights",
            UpgradeKind.WaveSize => "Bigger waves",
            UpgradeKind.HeroSword => "Hero sword",
            _ => "Hero armour",
        };

        static string UpgradeEffect(UpgradeKind kind, int level) => kind switch
        {
            UpgradeKind.Weapons => "Damage " + Balance.MinionDamageAt(level).ToString("0"),
            UpgradeKind.Armour => "Takes " + (Balance.MinionArmourAt(level) * 100f).ToString("0") + "% of every blow",
            UpgradeKind.Mining => Balance.MinionGatherRateAt(level).ToString("0.##") + " a second each",
            UpgradeKind.Lights => Balance.WaveBearersAt(level) + " light bearer" + (Balance.WaveBearersAt(level) == 1 ? "" : "s") + " a wave",
            UpgradeKind.WaveSize => "+" + Balance.WaveSizeBonusAt(level) + " minions a wave",
            UpgradeKind.HeroSword => "Swing " + Balance.HeroDamageAt(level).ToString("0"),
            _ => "Takes " + (Balance.HeroArmourAt(level) * 100f).ToString("0") + "% of every blow",
        };

        void DrawUpgradeMenu()
        {
            var font = Mathf.Max(14, Screen.height / 48);
            _menuStyle ??= new GUIStyle(GUI.skin.label) { richText = true, alignment = TextAnchor.MiddleLeft };
            _menuStyle.fontSize = font;
            _menuStyle.normal.textColor = new Color(1f, 0.92f, 0.75f);
            _menuTitleStyle ??= new GUIStyle(_menuStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _menuTitleStyle.fontSize = font + 4;
            _tabStyle ??= new GUIStyle(GUI.skin.button) { richText = true };
            _tabStyle.fontSize = font + 2;

            // Sized for the longest tab, so switching tabs never resizes the panel.
            var longest = 0;
            foreach (var t in MenuTabs)
                longest = Mathf.Max(longest, t.Count);
            var row = font * 3.4f;
            var gap = font * 0.6f;
            var w = Mathf.Min(Screen.width - 40f, font * 46f);
            var h = font * 9.5f + longest * (row + gap);
            var panel = new Rect((Screen.width - w) * 0.5f, Mathf.Max(10f, (Screen.height - h) * 0.5f), w, h);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0.05f, 0.04f, 0.03f, 0.92f), 0f, 8f);
            GUI.Label(new Rect(panel.x, panel.y + 8f, w, font * 2f), "Throne room: upgrades", _menuTitleStyle);

            // Tab headings.
            var tabW = (w - 32f) / MenuTabs.Length;
            var tabY = panel.y + font * 2.6f;
            for (var i = 0; i < MenuTabs.Length; i++)
            {
                var label = i == _menuTab ? "<b>" + MenuTabs[i].Title + "</b>" : "<color=#a09078>" + MenuTabs[i].Title + "</color>";
                var r = new Rect(panel.x + 16f + i * tabW, tabY, tabW - 6f, font * 2.2f);
                if (i == _menuTab)
                    GUI.DrawTexture(new Rect(r.x, r.yMax - 3f, r.width, 3f), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(1f, 0.8f, 0.4f), 0f, 0f);
                if (GUI.Button(r, label, _tabStyle))
                    _menuTab = i;
            }

            var tab = MenuTabs[_menuTab];
            var y = tabY + font * 2.6f;
            GUI.Label(new Rect(panel.x + 16f, y, w - 32f, font * 1.6f), "<color=#c8b898><i>" + tab.Note + "</i></color>", _menuStyle);
            y += font * 2f;

            for (var i = 0; i < tab.Count; i++)
            {
                var r = new Rect(panel.x + 16f, y, w - 32f, row);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(1f, 0.9f, 0.7f, 0.06f), 0f, 4f);
                var inner = new Rect(r.x + 10f, r.y, r.width - 20f, r.height);
                if (tab.Formations != null)
                    FormationRow(inner, tab.Formations[i], (i + 1).ToString());
                else
                    UpgradeRow(inner, tab.Rows[i], (i + 1).ToString());
                y += row + gap;
            }

            GUI.Label(new Rect(panel.x, panel.yMax - font * 2.2f, w, font * 1.8f),
                "<color=#c8b898>Tab switch tabs    1-" + tab.Count + " buy    Esc or E close</color>", _menuTitleStyle);
        }

        void UpgradeRow(Rect r, UpgradeKind kind, string key)
        {
            var level = _world.UpgradeLevel(kind);
            var cost = _world.UpgradeCost(kind);
            var text = "<b>[" + key + "] " + UpgradeName(kind) + "</b>  level " + level + "/" + Balance.UpgradeMax(kind) +
                       "   <color=#c8b898>" + UpgradeEffect(kind, level) + "</color>";
            if (cost == null)
            {
                text += "   <color=#80e080>maxed</color>";
            }
            else
            {
                text += "  →  " + UpgradeEffect(kind, level + 1) + "\n<color=#c8b898>Cost:</color> ";
                foreach (var c in cost)
                {
                    var hex = _world.Stockpile[c.Kind] >= c.Amount ? "#f0e0c0" : "#ff7060";
                    text += "<color=" + hex + ">" + c.Amount + " " + c.Kind + "</color>   ";
                }
            }

            GUI.Label(new Rect(r.x, r.y, r.width - 110f, r.height), text, _menuStyle);
            GUI.enabled = _world.CanBuy(kind);
            if (GUI.Button(new Rect(r.xMax - 100f, r.y + r.height * 0.2f, 100f, r.height * 0.6f), cost == null ? "Maxed" : "Buy"))
                Buy(kind);
            GUI.enabled = true;
        }

        // Objectives still guarded by a camp on their lane.
        static readonly Color GuardedColor = new Color(1f, 0.55f, 0.4f);

        static void Bar(Rect rect, float fraction, Color fill)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0f, 0f, 0f, 0.8f), 0f, 0f);
            var inner = new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * Mathf.Clamp01(fraction), rect.height - 2f);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, fill, 0f, 0f);
        }

        // A small bar over each monster that is hurt or hunting; idle, unhurt ones stay clean.
        // Over each lair: its health once it has been struck, and a countdown while its cleared
        // camp waits to come back.
        void DrawLairs()
        {
            _smallStyle ??= new GUIStyle(_labelStyle) { fontSize = Mathf.Max(12, Screen.height / 52) };
            var w = Mathf.Max(48f, Screen.height / 16f);
            var h = Mathf.Max(5f, Screen.height / 150f);
            for (var i = 0; i < _world.Camps.Count; i++)
            {
                var camp = _world.Camps[i];
                var lair = camp.Lair;
                if (lair.Destroyed)
                    continue;
                var sp = _camera.WorldToScreenPoint(new Vector3(lair.Position.X, FloorHeight, lair.Position.Y + lair.Half * 1.3f));
                var gy = Screen.height - sp.y;
                if (sp.x < -w || sp.x > Screen.width + w || gy < -40f || gy > Screen.height + 40f)
                    continue;
                if (lair.Health < lair.MaxHealth)
                    Bar(new Rect(sp.x - w * 0.5f, gy - h, w, h), lair.Health / lair.MaxHealth, new Color(0.9f, 0.55f, 0.2f));
                if (camp.Respawn is float left)
                {
                    var old = _labelStyle;
                    _labelStyle = _smallStyle;
                    var lh = LineHeight(_smallStyle);
                    ShadowedLabel(new Rect(sp.x - 150f, gy - h - 4f - lh, 300f, lh),
                        "Back in " + Mathf.CeilToInt(left) + "s", new Color(0.8f, 0.8f, 0.8f));
                    _labelStyle = old;
                }
            }
        }

        void DrawMonsterHealth()
        {
            var w = Mathf.Max(30f, Screen.height / 24f);
            var h = Mathf.Max(4f, Screen.height / 180f);
            for (var c = 0; c < _world.Camps.Count; c++)
            {
                var camp = _world.Camps[c];
                for (var i = 0; i < camp.Monsters.Count; i++)
                {
                    var m = camp.Monsters[i];
                    if (!m.Alive || (m.Health >= m.Stats.MaxHealth && m.State != MonsterState.Chase))
                        continue;
                    var sp = _camera.WorldToScreenPoint(new Vector3(m.Position.X, FloorHeight, m.Position.Y + m.Stats.Half * 1.8f));
                    Bar(new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h, w, h),
                        m.Health / m.Stats.MaxHealth, new Color(0.85f, 0.25f, 0.2f));
                }
            }
        }

        // The hero's health, bottom centre, with the debug invulnerability flag beside it.
        static Rect HeroHealthRect()
        {
            var w = Mathf.Max(200f, Screen.width / 4f);
            var h = Mathf.Max(14f, Screen.height / 40f);
            return new Rect((Screen.width - w) * 0.5f, Screen.height - h - Screen.height / 14f, w, h);
        }

        void DrawHeroHealth()
        {
            var rect = HeroHealthRect();
            var h = rect.height;
            Bar(rect, _world.HeroHealth / Balance.HeroMaxHealth, new Color(0.3f, 0.75f, 0.35f));
            ShadowedLabel(rect, "HP " + Mathf.CeilToInt(_world.HeroHealth) + " / " + Mathf.RoundToInt(Balance.HeroMaxHealth),
                Color.white);
            if (_world.Invulnerable)
                ShadowedLabel(new Rect(rect.x, rect.y - h - 6f, rect.width, h), "INVULNERABLE", new Color(1f, 0.45f, 0.4f));
        }

        // ---- Victory ----

        // Game seconds between the Gloam falling and the victory screen.
        const float VictoryDelay = 3f;
        bool _victory;
        float _victoryShownAt;
        GUIStyle _victoryTitleStyle;
        GUIStyle _victoryRowStyle;
        GUIStyle _victoryValueStyle;
        static readonly Color VictoryGold = new Color(1f, 0.85f, 0.45f);

        // The night lifting: a deep blue veil over the held world, the title, how the game went,
        // and the way to play again.
        void DrawVictory()
        {
            var fade = Mathf.Clamp01((Time.unscaledTime - _victoryShownAt) / 1.2f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, false, 0f, new Color(0.04f, 0.05f, 0.12f, 0.82f * fade), 0f, 0f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);

            var unit = Mathf.Max(14f, Screen.height / 40f);
            _victoryTitleStyle ??= new GUIStyle(_labelStyle) { fontSize = Mathf.RoundToInt(unit * 3.2f) };
            _victoryRowStyle ??= new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Normal, fontSize = Mathf.RoundToInt(unit) };
            _victoryValueStyle ??= new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(unit) };

            var y = Screen.height * 0.12f;
            var titleH = _victoryTitleStyle.fontSize * 1.4f;
            var labelStyle = _labelStyle;
            _labelStyle = _victoryTitleStyle;
            ShadowedLabel(new Rect(0f, y, Screen.width, titleH), "Victory", VictoryGold);
            _labelStyle = labelStyle;
            y += titleH;
            ShadowedLabel(new Rect(0f, y, Screen.width, unit * 1.6f), "The Gloam is slain, and the night lifts from the wilds.",
                new Color(0.85f, 0.88f, 1f));
            y += unit * 3f;

            // How it went.
            var time = _world.WonAt ?? _world.GameTime;
            var rows = new (string Label, string Value)[]
            {
                ("Time", Mathf.FloorToInt(time / 60f) + ":" + Mathf.FloorToInt(time % 60f).ToString("00")),
                ("Waves sent", _world.WavesSent + "  (" + _world.MinionsSent + " minions)"),
                ("Lanes secured", _world.LanesSecured + " / " + _world.Objectives.Count),
                ("Lairs razed", _world.LairsRazed.ToString()),
                ("Upgrades bought", _world.UpgradesBought.ToString()),
                ("Times the hero fell", _world.HeroDeaths.ToString()),
            };
            var rowH = unit * 1.7f;
            var w = Mathf.Min(Screen.width - 40f, unit * 22f);
            var x = (Screen.width - w) * 0.5f;
            var panel = new Rect(x - unit, y - unit * 0.6f, w + unit * 2f, rowH * (rows.Length + 2) + unit * 1.2f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                new Color(0f, 0f, 0f, 0.45f * fade), 0f, 10f);
            for (var i = 0; i < rows.Length; i++)
            {
                var r = new Rect(x, y, w, rowH);
                _victoryRowStyle.normal.textColor = new Color(0.8f, 0.82f, 0.9f, fade);
                GUI.Label(r, rows[i].Label, _victoryRowStyle);
                _victoryValueStyle.normal.textColor = new Color(1f, 0.95f, 0.85f, fade);
                GUI.Label(r, rows[i].Value, _victoryValueStyle);
                y += rowH;
            }

            // Everything gathered, as the stockpile shows it: icon and count.
            _victoryRowStyle.normal.textColor = new Color(0.8f, 0.82f, 0.9f, fade);
            GUI.Label(new Rect(x, y, w, rowH), "Gathered", _victoryRowStyle);
            y += rowH;
            var cell = w / AllResources.Length;
            var icon = unit * 1.3f;
            for (var i = 0; i < AllResources.Length; i++)
            {
                var kind = AllResources[i];
                var cx = x + cell * i;
                GUI.DrawTexture(new Rect(cx, y + (rowH - icon) * 0.5f, icon, icon), ResourceIcon(kind), ScaleMode.ScaleToFit, true);
                _victoryRowStyle.normal.textColor = new Color(1f, 0.95f, 0.85f, fade);
                GUI.Label(new Rect(cx + icon + 6f, y, cell - icon - 6f, rowH), _world.Gathered[kind].ToString(), _victoryRowStyle);
            }

            y = panel.yMax + unit * 1.5f;

            // The way on: keys, or the buttons.
            var bw = unit * 9f;
            var bh = unit * 2.2f;
            if (GUI.Button(new Rect(Screen.width * 0.5f - bw - unit * 0.5f, y, bw, bh), "Play again  (R)"))
                Restart();
            if (GUI.Button(new Rect(Screen.width * 0.5f + unit * 0.5f, y, bw, bh), "Quit  (Esc)"))
                Quit();
            GUI.color = old;
        }

        void DrawDeath()
        {
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, false, 0f, new Color(0.15f, 0f, 0f, 0.45f), 0f, 0f);
            var mid = Screen.height * 0.4f;
            var lh = LineHeight(_labelStyle);
            ShadowedLabel(new Rect(0f, mid - lh, Screen.width, lh), "You died", new Color(1f, 0.5f, 0.45f));
            ShadowedLabel(new Rect(0f, mid, Screen.width, lh),
                "Back on your feet at the castle in " + Mathf.CeilToInt(_world.Respawn ?? 0f), Color.white);
        }

        // The stockpile across the top centre: a swatch and a count per resource, plus the debug
        // speed when it is not 1x. Returns the panel's bottom edge, for whatever must stay below it.
        float DrawStockpile()
        {
            _hudStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Max(14, Screen.height / 38),
            };
            var h = _hudStyle.fontSize * 2f;
            // Icon and count per resource: with six of them, names would crowd the bar, and the
            // icons are the same ones that mark the map.
            var cell = _hudStyle.fontSize * 3.8f;
            var count = AllResources.Length + (Time.timeScale != 1f ? 1 : 0);
            var panel = new Rect((Screen.width - cell * count) * 0.5f - 10f, 6f, cell * count + 20f, h);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0f, 0f, 0f, 0.55f), 0f, 6f);

            var swatch = _hudStyle.fontSize * 1.2f;
            for (var i = 0; i < AllResources.Length; i++)
            {
                var kind = AllResources[i];
                var x = panel.x + 10f + cell * i;
                GUI.DrawTexture(new Rect(x + 4f, panel.y + (h - swatch) * 0.5f, swatch, swatch),
                    ResourceIcon(kind), ScaleMode.ScaleToFit, true);
                _hudStyle.normal.textColor = new Color(1f, 0.95f, 0.85f);
                GUI.Label(new Rect(x + swatch + 10f, panel.y, cell - swatch - 10f, h), _world.Stockpile[kind].ToString(), _hudStyle);
            }

            if (Time.timeScale != 1f)
            {
                _hudStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
                GUI.Label(new Rect(panel.x + 10f + cell * AllResources.Length + 4f, panel.y, cell * 1.6f, h),
                    "x" + Time.timeScale, _hudStyle);
            }

            // Next wave out to each discovered objective.
            var waves = "";
            for (var i = 0; i < _world.Objectives.Count; i++)
            {
                if (!_world.Discovered(i))
                    continue;
                waves += (waves.Length == 0 ? "Next wave:  " : "    ") +
                         _world.Objectives[i].Name + " " + Mathf.CeilToInt(_world.NextWave(i)) + "s";
            }

            if (waves.Length == 0)
                return panel.yMax;
            _smallStyle ??= new GUIStyle(_labelStyle) { fontSize = Mathf.Max(12, Screen.height / 52) };
            var line = new Rect(0f, panel.yMax + 2f, Screen.width, _smallStyle.fontSize * 1.6f);
            var old = _labelStyle;
            _labelStyle = _smallStyle;
            ShadowedLabel(line, waves, MinionColor);
            _labelStyle = old;
            return line.yMax;
        }

        Rect HeroBarRect()
        {
            var hp = _camera.WorldToScreenPoint(new Vector3(_world.Hero.X, FloorHeight, _world.Hero.Y));
            var w = Mathf.Max(60f, Screen.height / 12f);
            var h = Mathf.Max(6f, Screen.height / 120f);
            return new Rect(hp.x - w * 0.5f, Screen.height - hp.y + Screen.height / 30f, w, h);
        }

        void DrawHeroBar(float progress, Color color, string text)
        {
            var bar = HeroBarRect();
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, Color.black, 0f, 0f);
            var fill = new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * Mathf.Clamp01(progress), bar.height - 2f);
            GUI.DrawTexture(fill, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, color, 0f, 0f);
            ShadowedLabel(new Rect(bar.center.x - 300f, bar.yMax, 600f, LineHeight(_labelStyle)), text, Color.Lerp(color, Color.white, 0.4f));
        }

        // line 0 sits just under the hero; each further line one row lower.
        void DrawHeroText(string text, Color color, int line = 0)
        {
            var bar = HeroBarRect();
            // As wide as the screen, so even the longest prompt ("Defeat the ... and the ... to
            // gather ...") fits on one line, and lines spaced by the font's own height -- a fixed
            // box squashed and overlapped them once the font grew with a tall screen.
            var h = LineHeight(_labelStyle);
            var w = Screen.width - 40f;
            ShadowedLabel(new Rect(bar.center.x - w * 0.5f, bar.y - 4f + line * h, w, h), text, color);
        }

        void DrawFloatingText()
        {
            for (var i = _floating.Count - 1; i >= 0; i--)
            {
                var f = _floating[i];
                var age = Time.time - f.Born;
                if (age >= FloatingTextLife)
                {
                    _floating.RemoveAt(i);
                    continue;
                }

                var t = age / FloatingTextLife;
                var sp = _camera.WorldToScreenPoint(f.At);
                // Rises off the hero's head, fading over the back half of its life.
                var y = Screen.height - sp.y - Screen.height / 25f - t * Screen.height / 12f;
                var color = f.Color;
                color.a = t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
                // Pops in big and settles to its size over the first tenth of its life.
                var pop = t < 0.1f ? Mathf.Lerp(1.7f, 1f, t / 0.1f) : 1f;
                _floatStyle ??= new GUIStyle(_labelStyle);
                _floatStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(_labelStyle.fontSize * f.Size * pop));
                var h = _floatStyle.fontSize * 1.6f;
                var plain = _labelStyle;
                _labelStyle = _floatStyle;
                ShadowedLabel(new Rect(sp.x - 150f, y - h * 0.5f, 300f, h), f.Text, color);
                _labelStyle = plain;
            }
        }

        // Centred bold text with a one-pixel drop shadow, readable over bright torchlight.
        // A line of text in style s, with room above and below its letters.
        static float LineHeight(GUIStyle s) => Mathf.Max(18f, s.fontSize * 1.5f);

        void ShadowedLabel(Rect rect, string text, Color color)
        {
            var shadow = Color.black;
            shadow.a = color.a;
            _labelStyle.normal.textColor = shadow;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, _labelStyle);
            _labelStyle.normal.textColor = color;
            GUI.Label(rect, text, _labelStyle);
        }

        // Labels are centred text in a wide rect, so overlaps are judged on a narrower box: roughly
        // where the words actually are.
        bool Overlaps(Rect rect)
        {
            for (var i = 0; i < _placedLabels.Count; i++)
            {
                if (rect.Overlaps(_placedLabels[i]))
                    return true;
            }

            return false;
        }

        // ---- Minions ----

        // The castle's own colour: the minions' tunics, their minimap dots and health bars.
        static readonly Color MinionColor = new Color(0.45f, 0.7f, 1f);

        // A light bearer's lantern: the torches' warm colour, a small pool round the wave. No
        // shadows -- there can be dozens of bearers out, and each shadowed point light redraws
        // six shadow maps a frame.
        const float BearerLightRange = 6f;
        const float BearerLightIntensity = 1.3f;
        const float BearerLightHeight = 1f;

        // Headroom in pixelLightCount for bearers' lanterns on top of the torches and the hero.
        const int BearerLightBudget = 24;

        // A wave lost in the dark: greyed and fading.
        static readonly Color LostTint = new Color(0.45f, 0.5f, 0.6f);

        sealed class MinionView
        {
            public SpriteRenderer Renderer;
            public Transform Lantern; // bearers only
            public Light LanternLight;
            public float LostSince = -1f;
        }

        readonly System.Collections.Generic.Dictionary<Minion, MinionView> _minionViews =
            new System.Collections.Generic.Dictionary<Minion, MinionView>();
        readonly System.Collections.Generic.HashSet<Minion> _minionsSeen = new System.Collections.Generic.HashSet<Minion>();
        readonly System.Collections.Generic.List<Minion> _minionsGone = new System.Collections.Generic.List<Minion>();
        readonly System.Collections.Generic.HashSet<Wave> _wavesMourned = new System.Collections.Generic.HashSet<Wave>();
        // One sprite per look: bearer or not, by the weapons and armour its wave set out with.
        readonly System.Collections.Generic.Dictionary<(bool, int, int), Sprite> _minionSprites =
            new System.Collections.Generic.Dictionary<(bool, int, int), Sprite>();

        // One sprite per living minion, made as it sets out and dropped as it dies; it faces the
        // way it is walking. Bearers carry a lantern sprite and a real light; a lost wave greys
        // and fades, with "Lost in the dark" over it once.
        void ShowMinions()
        {
            _minionsSeen.Clear();
            for (var w = 0; w < _world.Waves.Count; w++)
            {
                var wave = _world.Waves[w];
                if (wave.Lost && _wavesMourned.Add(wave) && wave.Minions.Count > 0)
                {
                    var p = wave.Minions[0].Position;
                    AddFloating(new Vector3(p.X, FloorHeight, p.Y), "Lost in the dark", LostTint);
                }

                for (var i = 0; i < wave.Minions.Count; i++)
                {
                    var m = wave.Minions[i];
                    _minionsSeen.Add(m);
                    if (!_minionViews.TryGetValue(m, out var view))
                    {
                        view = CreateMinionView(m);
                        _minionViews.Add(m, view);
                    }

                    var renderer = view.Renderer;
                    var at = new Vector3(m.Position.X, FloorHeight + 0.004f, m.Position.Y);
                    var dx = at.x - renderer.transform.position.x;
                    if (Mathf.Abs(dx) > 0.001f)
                        renderer.flipX = dx < 0f;
                    renderer.transform.position = at;
                    if (view.Lantern != null)
                    {
                        view.Lantern.position = new Vector3(m.Position.X, BearerLightHeight, m.Position.Y);
                        view.LanternLight.enabled = !m.LightOut;
                    }

                    if (wave.Lost)
                    {
                        if (view.LostSince < 0f)
                            view.LostSince = Time.time;
                        var fade = 1f - Mathf.Clamp01((Time.time - view.LostSince) / Balance.LostFadeTime);
                        var c = LostTint;
                        c.a = fade;
                        renderer.color = c;
                    }
                    else
                    {
                        renderer.color = m.SinceHurt < HitFlashTime ? HitTint : m.LightOut ? SnuffedTint : Color.white;
                    }
                }
            }

            _minionsGone.Clear();
            foreach (var pair in _minionViews)
            {
                if (!_minionsSeen.Contains(pair.Key))
                    _minionsGone.Add(pair.Key);
            }

            for (var i = 0; i < _minionsGone.Count; i++)
            {
                var view = _minionViews[_minionsGone[i]];
                Destroy(view.Renderer.gameObject);
                if (view.Lantern != null)
                    Destroy(view.Lantern.gameObject);
                _minionViews.Remove(_minionsGone[i]);
            }

            // Waves gone entirely need no more remembering.
            _wavesMourned.RemoveWhere(w => !ContainsWave(w));
        }

        bool ContainsWave(Wave wave)
        {
            for (var i = 0; i < _world.Waves.Count; i++)
            {
                if (_world.Waves[i] == wave)
                    return true;
            }

            return false;
        }

        MinionView CreateMinionView(Minion m)
        {
            var size = Balance.MinionHalf * 2f * 2.6f;
            var look = (m.Bearer, m.Wave.WeaponLevel, m.Wave.ArmourLevel);
            if (!_minionSprites.TryGetValue(look, out var sprite))
            {
                sprite = PixelSprite(MinionPixels.CreateArgb(look.Item1, look.Item2, look.Item3),
                    MinionPixels.Width, MinionPixels.Height, size);
                _minionSprites.Add(look, sprite);
            }
            var go = new GameObject(m.Bearer ? "Light bearer" : "Minion");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var view = new MinionView { Renderer = renderer };
            if (m.Bearer)
            {
                // A sibling, not a child: the sprite is rotated flat, which would tip a child's
                // offset sideways (see CreateHeroLight).
                var lantern = new GameObject("Lantern");
                lantern.transform.SetParent(transform, false);
                var light = lantern.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = BearerLightRange;
                light.intensity = BearerLightIntensity;
                light.color = TorchColor;
                light.shadows = LightShadows.None;
                view.Lantern = lantern.transform;
                view.LanternLight = light;
            }

            return view;
        }

        // Minion health: green, to tell it apart from the monsters' red at a glance.
        static readonly Color MinionHealthColor = new Color(0.35f, 0.85f, 0.4f);

        // Over each minion's head, the size of a monster's bar: how much working life it has
        // left. Then, at each discovered lane's spawn point, a countdown to its next wave.
        void DrawMinions()
        {
            var w = Mathf.Max(26f, Screen.height / 30f);
            var h = Mathf.Max(4f, Screen.height / 180f);
            for (var wi = 0; wi < _world.Waves.Count; wi++)
            {
                var wave = _world.Waves[wi];
                for (var i = 0; i < wave.Minions.Count; i++)
                {
                    var m = wave.Minions[i];
                    var sp = _camera.WorldToScreenPoint(new Vector3(m.Position.X, FloorHeight, m.Position.Y + 0.5f));
                    var gy = Screen.height - sp.y;
                    if (sp.x < -w || sp.x > Screen.width + w || gy < 0f || gy > Screen.height)
                        continue;
                    Bar(new Rect(sp.x - w * 0.5f, gy - h, w, h), m.Health / m.MaxHealth, MinionHealthColor);
                }
            }

            for (var lane = 0; lane < _world.Objectives.Count; lane++)
            {
                if (!_world.Discovered(lane))
                    continue;
                var at = _world.LaneStart(lane);
                var sp = _camera.WorldToScreenPoint(new Vector3(at.X, FloorHeight, at.Y));
                var gy = Screen.height - sp.y;
                if (sp.x < -100f || sp.x > Screen.width + 100f || gy < -30f || gy > Screen.height + 30f)
                    continue;
                // A small banner-ish marker on the spawn spot, then the countdown over it.
                var dot = Mathf.Max(8f, Screen.height / 70f);
                GUI.DrawTexture(new Rect(sp.x - dot * 0.5f - 1f, gy - dot * 0.5f - 1f, dot + 2f, dot + 2f), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, false, 0f, Color.black, 0f, dot);
                GUI.DrawTexture(new Rect(sp.x - dot * 0.5f, gy - dot * 0.5f, dot, dot), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, false, 0f, MinionColor, 0f, dot);
                var next = _world.WavesPaused ? "Waves paused" : "Next wave " + Mathf.CeilToInt(_world.NextWave(lane)) + "s";
                var lh = LineHeight(_labelStyle);
                ShadowedLabel(new Rect(sp.x - 250f, gy - dot - 2f - lh, 500f, lh), next, MinionColor);
            }
        }

        // Announcements across the top, under the stockpile, fading out over their last second.
        void DrawToasts(float top)
        {
            var y = top + 8f;
            for (var i = _toasts.Count - 1; i >= 0; i--)
            {
                var age = Time.unscaledTime - _toasts[i].Born;
                if (age > ToastLife)
                {
                    _toasts.RemoveAt(i);
                    continue;
                }

                var color = new Color(0.75f, 1f, 0.75f, Mathf.Clamp01(ToastLife - age));
                var lh = LineHeight(_labelStyle);
                ShadowedLabel(new Rect(0f, y, Screen.width, lh), _toasts[i].Text, color);
                y += lh;
            }
        }

        // ---- Minimap ----

        // Bottom-right, square, above the controls line.
        static Rect MinimapRect()
        {
            var size = Mathf.Clamp(Screen.height * 0.26f, 140f, 260f);
            return new Rect(Screen.width - size - 12f, Screen.height - size - 44f, size, size);
        }

        // The whole map at a glance: lanes, keep and objectives, every camp -- red while it
        // stands, blue while warded, grey while it waits to respawn, gone once its lair is razed --
        // and the hero.
        void DrawMinimap()
        {
            var r = MinimapRect();
            var b = _world.Bounds;
            Rect Area(Aabb a)
            {
                var x0 = r.x + (a.Left - b.Left) / b.W * r.width;
                var x1 = r.x + (a.Right - b.Left) / b.W * r.width;
                var y0 = r.y + (b.Top - a.Top) / b.H * r.height;
                var y1 = r.y + (b.Top - a.Bottom) / b.H * r.height;
                // At least 2px either way, so a 4 m lane still shows.
                return new Rect(x0, y0, Mathf.Max(2f, x1 - x0), Mathf.Max(2f, y1 - y0));
            }

            void Dot(Vec2 at, float size, Color color)
            {
                var x = r.x + (at.X - b.Left) / b.W * r.width;
                var y = r.y + (b.Top - at.Y) / b.H * r.height;
                GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, false, 0f, color, 0f, size * 0.5f);
            }

            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                new Color(0.06f, 0.08f, 0.05f, 0.95f), 0f, 6f);
            for (var i = 0; i < _world.Surfaces.Count; i++)
            {
                var s = _world.Surfaces[i];
                if (s.Kind == SurfaceKind.Path)
                    GUI.DrawTexture(Area(s.Box), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                        new Color(0.55f, 0.4f, 0.25f, 0.9f), 0f, 0f);
                else if (s.Kind == SurfaceKind.Stone)
                    GUI.DrawTexture(Area(s.Box), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                        new Color(0.55f, 0.5f, 0.45f, 0.9f), 0f, 0f);
            }

            for (var i = 0; i < _world.Objectives.Count; i++)
            {
                var o = _world.Objectives[i];
                var c = ResourceColor(o.Resource);
                c.a = _world.LaneOpen(i) ? 0.85f : 0.4f;
                GUI.DrawTexture(Area(o.Area), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, c, 0f, 2f);
            }

            for (var i = 0; i < _world.WildSpots.Count; i++)
            {
                var c = ResourceColor(_world.WildSpots[i].Resource);
                c.a = 0.85f;
                GUI.DrawTexture(Area(_world.WildSpots[i].Area), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, c, 0f, 2f);
            }

            if (_world.ArenaFound)
            {
                GUI.DrawTexture(Area(CastleWorld.ArenaFloor), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f,
                    new Color(0.45f, 0.3f, 0.6f, 0.85f), 0f, 4f);
            }

            var dot = Mathf.Max(5f, r.width / 30f);
            if (_world.ArenaFound && _world.Gloam.Alive)
            {
                Dot(_world.Gloam.Position, dot * 1.6f, Color.black);
                Dot(_world.Gloam.Position, dot * 1.6f - 2f, new Color(0.75f, 0.5f, 1f));
            }

            for (var i = 0; i < _world.Camps.Count; i++)
            {
                var camp = _world.Camps[i];
                if (camp.Gone)
                    continue;
                var color = camp.Cleared ? new Color(0.5f, 0.5f, 0.5f)
                    : !_world.LaneOpen(camp.Objective) ? WardTint
                    : new Color(0.95f, 0.25f, 0.2f);
                Dot(camp.Center, dot, Color.black);
                Dot(camp.Center, dot - 2f, color);
            }

            for (var w = 0; w < _world.Waves.Count; w++)
            {
                var wave = _world.Waves[w];
                for (var i = 0; i < wave.Minions.Count; i++)
                    Dot(wave.Minions[i].Position, Mathf.Max(3f, dot * 0.5f),
                        wave.Minions[i].Lit ? new Color(1f, 0.85f, 0.35f) : MinionColor);
            }

            if (!_world.HeroDead)
            {
                Dot(_world.Hero, dot + 1f, Color.black);
                Dot(_world.Hero, dot - 1f, Color.white);
            }
        }

        GameObject CreateBlock(Aabb box, float baseY, float height, Color color, string name, bool castsShadow)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(box.W, height, box.H);
            go.transform.position = new Vector3(box.CenterX, baseY + height * 0.5f, box.CenterY);

            // Resources/BlockMaterial.mat (see AssetGenerator) keeps the Standard shader from
            // being stripped out of the build -- a bare CreatePrimitive default material has no
            // serialized reference anywhere, so it renders as missing-shader magenta once built.
            _blockMaterial ??= Resources.Load<Material>("BlockMaterial");
            var renderer = go.GetComponent<Renderer>();
            renderer.material = new Material(_blockMaterial) { color = color };
            renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return go;
        }

        // One white unit square, shared by every flame and tinted per renderer.
        Sprite FlameSprite()
        {
            if (_flameSprite != null)
                return _flameSprite;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _flameSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return _flameSprite;
        }

        GameObject CreateHero()
        {
            var go = new GameObject("Hero");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat, facing the top-down camera

            var renderer = go.AddComponent<SpriteRenderer>();
            var size = CastleWorld.HeroHalf * 2f;
            renderer.sprite = Sprite.Create(
                CreateTexture(
                    HeroPixels.CreateArgb(),
                    HeroPixels.Width,
                    HeroPixels.Height,
                    TextureWrapMode.Clamp),
                new Rect(0f, 0f, HeroPixels.Width, HeroPixels.Height),
                new Vector2(0.5f, 0.5f),
                HeroPixels.Width / size);
            // The hero sits outside the lighting: the default sprite material is unlit, so no
            // light or shadow changes his colour, and he casts no shadow of his own -- which is
            // also what stops his own light throwing a streak of him across the ground.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        // A sibling of the hero rather than a child of him: his GameObject is rotated flat to face
        // the camera, and a child's offset is expressed in that rotated space, so lifting the light
        // to head height would push it out along world Z instead of up. Parented to the unrotated
        // root, it is placed each frame in Update, as the hero already is.
        GameObject CreateHeroLight()
        {
            var go = new GameObject("Hero light");
            go.transform.SetParent(transform, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = HeroLightRange;
            light.color = TorchColor;
            light.intensity = HeroLightIntensity;
            // Shadows, as the torches have: it is what stops him lighting the next room through a
            // wall. His is the one shadow map that genuinely redraws, since he moves.
            light.shadows = LightShadows.Hard;
            return go;
        }

        static Texture2D CreateTexture(uint[] argb, int width, int height, TextureWrapMode wrap)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = wrap
            };

            var colors = new Color32[argb.Length];
            for (var i = 0; i < argb.Length; i++)
            {
                // Unity textures are bottom-up; the shared pixels are top-down.
                var srcY = i / width;
                var x = i % width;
                var dstY = height - 1 - srcY;
                var p = argb[i];
                colors[dstY * width + x] = new Color32(
                    (byte)(p >> 16),
                    (byte)(p >> 8),
                    (byte)p,
                    (byte)(p >> 24));
            }

            tex.SetPixels32(colors);
            tex.Apply();
            return tex;
        }
    }
}
