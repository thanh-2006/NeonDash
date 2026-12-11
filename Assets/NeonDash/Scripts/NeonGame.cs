using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonDash
{
    public class NeonGame : MonoBehaviour
    {
        enum State { Menu, Playing, Paused, Dead, Won, Board }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { new GameObject("NeonDash").AddComponent<NeonGame>(); }

        static readonly string[] Skins = { "player_cube", "player_robot", "player_devil" };

        class Spin { public Transform t; public float speed; }
        class Pulse { public Transform t; public float size; }
        class Bit { public Transform t; public SpriteRenderer r; public Vector2 v; public float life, max, size, gravity; }

        static readonly string[] Modes = { "DỄ", "KHÓ", "ĐỊA NGỤC" };
        static readonly float[] ModeSpeed = { 0.72f, 1f, 1.25f };
        static readonly string[] BuiltIn = { "Neon Chạy", "Lửa Đêm", "Sao Băng", "Cơn Lốc" };
        static readonly string[] LevelNames = { "Đêm Tím", "Lò Lửa" };
        // Tên file nhạc không dấu -> tên hiện trong menu
        static readonly Dictionary<string, string> SongTitles = new Dictionary<string, string>
        {
            { "Ai Hong Nhan Remix", "Ải Hồng Nhan Remix" },
            { "Xin Dung Roi Xa Anh Remix", "Xin Đừng Rời Xa Anh Remix" }
        };

        int mode, songIndex;
        string playerName = "Người chơi";
        int boardLevel, boardMode, lastRank;
        State boardReturn = State.Menu;
        float runTime;
        Sim checkpoint;
        readonly List<string> songNames = new List<string>();
        readonly List<AudioClip> songClips = new List<AudioClip>();
        State state = State.Menu;
        Level level; Sim sim;
        int levelIndex, skin, attempts;
        float acc, deadTime, spin, shake, camY = 4f;
        bool pressQueued, waitRelease;
        Transform world, player, playerArt, camT;
        Camera cam;
        SpriteRenderer playerRenderer, playerGlow;
        Material material;
        TrailRenderer trail;
        AudioSource music, sfx;
        AudioClip boom, ding;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly List<Spin> spins = new List<Spin>();
        readonly List<Pulse> pulses = new List<Pulse>();
        readonly List<Transform> waves = new List<Transform>();
        readonly Transform[,] background = new Transform[3, 3];
        readonly SpriteRenderer[,] backgroundArt = new SpriteRenderer[3, 3];
        readonly Bit[] bits = new Bit[220];
        int nextBit;
        GUIStyle title, label, button, small, left, songStyle, field, heading;
        Texture2D pixel;

        void Awake()
        {
            Application.targetFrameRate = 120;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            material = new Material(shader);

            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camT = cam.transform;

            music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.volume = 0.45f;
            sfx = gameObject.AddComponent<AudioSource>();
            for (int i = 0; i < BuiltIn.Length; i++) { songNames.Add(BuiltIn[i]); songClips.Add(Song(i)); }
            var external = new List<AudioClip>(Resources.LoadAll<AudioClip>("NeonDash/Music"));
            external.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
            foreach (var clip in external)
            {
                string pretty;
                songNames.Add(SongTitles.TryGetValue(clip.name, out pretty) ? pretty : clip.name);
                songClips.Add(clip);
            }
            mode = Mathf.Clamp(PlayerPrefs.GetInt("nd_mode", 0), 0, Modes.Length - 1);
            // Mặc định: bài mp3 đầu tiên (nếu có). Lưu theo tên để thêm bài mới không làm lệch vị trí.
            songIndex = BuiltIn.Length < songNames.Count ? BuiltIn.Length : 0;
            int saved = songNames.IndexOf(PlayerPrefs.GetString("nd_songname", ""));
            if (saved >= 0) songIndex = saved;
            playerName = CleanName(PlayerPrefs.GetString("nd_name", playerName));
            boom = Noise(); ding = Tone();

            string[] layers = { "sky", "far", "near" };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var r = Make("bg_blue_" + layers[i], transform, Vector2.zero, 22f, 12f, -30 + i * 10);
                    background[i, j] = r.transform; backgroundArt[i, j] = r;
                }

            for (int i = 0; i < bits.Length; i++)
            {
                var r = Make("particle_square", transform, Vector2.zero, 0.3f, 0.3f, 12);
                r.enabled = false;
                bits[i] = new Bit { t = r.transform, r = r };
            }

            skin = Mathf.Clamp(PlayerPrefs.GetInt("nd_skin", 0), 0, Skins.Length - 1);
            Load(0);
        }

        // ---------- dựng hình ----------

        Sprite Get(string name)
        {
            Sprite s;
            if (sprites.TryGetValue(name, out s)) return s;
            s = Resources.Load<Sprite>("NeonDash/" + name);
            if (s != null) { sprites[name] = s; return s; }
            var tex = Resources.Load<Texture2D>("NeonDash/" + name);
            if (tex == null) { Debug.LogWarning("Thiếu hình: " + name); tex = Texture2D.whiteTexture; }
            tex.wrapMode = TextureWrapMode.Clamp;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
            sprites[name] = s;
            return s;
        }

        SpriteRenderer Make(string name, Transform parent, Vector2 pos, float w, float h, int order, Color? tint = null)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(parent, false);
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.color = tint ?? Color.white;
            Fit(r, name, w, h);
            r.transform.localPosition = pos - (Vector2)parent.position;
            return r;
        }

        void Fit(SpriteRenderer r, string name, float w, float h)
        {
            r.sprite = Get(name);
            var size = r.sprite.bounds.size;
            r.transform.localScale = new Vector3(w / size.x, h / size.y, 1);
        }

        void Glow(Vector2 pos, float size, Color c, int order, bool pulse)
        {
            c.a = 0.55f;
            var r = Make("glow", world, pos, size, size, order, c);
            if (pulse) pulses.Add(new Pulse { t = r.transform, size = r.transform.localScale.x });
        }

        void Load(int index)
        {
            levelIndex = index;
            spins.Clear(); pulses.Clear(); waves.Clear();
            if (world != null) { world.gameObject.SetActive(false); Destroy(world.gameObject); world = null; }

            // Nếu Scene đã có màn dựng sẵn (menu NeonDash > Dựng màn chơi vào Scene) thì dùng nó.
            NeonLevelRoot sceneRoot = null;
            foreach (var r in FindObjectsByType<NeonLevelRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.index == index) sceneRoot = r;
            if (sceneRoot != null) { LoadFromScene(sceneRoot); return; }

            level = Level.Make(index);
            world = new GameObject("World").transform;
            world.SetParent(transform, false);

            string theme = level.fire ? "fire" : "blue";
            Color accent = level.fire ? new Color(1f, 0.55f, 0.1f) : new Color(0.2f, 0.85f, 1f);
            string[] layers = { "sky", "far", "near" };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) Fit(backgroundArt[i, j], "bg_" + theme + "_" + layers[i], 22f, 12f);

            for (int x = -12; x < level.length + 24; x++)
            {
                Make("block_" + theme + "_top", world, new Vector2(x + 0.5f, -0.5f), 1, 1, 0);
                Make("block_" + theme + "_fill", world, new Vector2(x + 0.5f, -1.5f), 1, 1, 0);
                var roof = Make("block_" + theme + "_top", world, new Vector2(x + 0.5f, Sim.Ceiling + 0.5f), 1, 1, 0);
                roof.flipY = true;
            }
            for (int x = -12; x < level.length + 24; x += 4)
            {
                Color liquid = level.fire ? new Color(1f, 0.42f, 0.04f, 1f) : new Color(0.08f, 0.45f, 1f, 0.9f);
                waves.Add(Make("wave", world, new Vector2(x, -1.9f), 4.05f, 1.5f, 15, liquid).transform);
            }
            Random.InitState(index + 5);
            for (int x = 0; x < level.length; x += 6)
                Glow(new Vector2(x + Random.value * 5, -1.4f + Random.value * 0.4f), 3f, accent, 16, true);

            for (int x = 12; x < level.length; x += 13)
            {
                float y = 7.6f + Random.value * 0.7f;
                if (level.fire) Make("crusher", world, new Vector2(x, y), 2.4f, 3.2f, -6, new Color(0.9f, 0.8f, 0.85f, 0.9f));
                else Make("hang_blue", world, new Vector2(x, y), 1.5f, 3f, -6, new Color(1f, 1f, 1f, 0.85f));
            }
            for (int x = 3; x < level.length; x += 9)
                Make("beam", world, new Vector2(x + Random.value * 4, 4.5f), 0.5f + Random.value, 11f, -8, new Color(accent.r, accent.g, accent.b, 0.35f));

            foreach (var it in level.items) Build(it, theme, accent);

            Make("finish_line", world, new Vector2(level.length, 2f), 1f, 4f, 5);
            Make("finish_line", world, new Vector2(level.length, 6f), 1f, 4f, 5);
            ResetRun();
        }

        void LoadFromScene(NeonLevelRoot root)
        {
            foreach (var r in FindObjectsByType<NeonLevelRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                r.gameObject.SetActive(r == root);

            level = ReadLevel(root);
            string theme = level.fire ? "fire" : "blue";
            string[] layers = { "sky", "far", "near" };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) Fit(backgroundArt[i, j], "bg_" + theme + "_" + layers[i], 22f, 12f);

            foreach (var a in root.GetComponentsInChildren<NeonAnim>(true))
            {
                if (a.type == NeonAnim.AnimType.Spin) spins.Add(new Spin { t = a.transform, speed = a.speed });
                else if (a.type == NeonAnim.AnimType.Pulse) pulses.Add(new Pulse { t = a.transform, size = a.transform.localScale.x });
                else waves.Add(a.transform);
            }
            ResetRun();
        }

        // Đọc màn chơi từ các object NeonItem trong Scene: vị trí object = vị trí va chạm.
        static Level ReadLevel(NeonLevelRoot root)
        {
            var l = new Level { name = root.levelName, fire = root.fire, length = root.length };
            var finish = root.transform.Find("Finish");
            if (finish != null) l.length = finish.position.x;
            foreach (var n in root.GetComponentsInChildren<NeonItem>(true))
                l.items.Add(new Item(n.kind, n.transform.position.x, n.transform.position.y, n.w, n.h));
            return l;
        }

        void Build(Item it, string theme, Color accent)
        {
            Vector2 cell = new Vector2(it.x + 0.5f, it.y + 0.5f);
            switch (it.kind)
            {
                case Kind.Block:
                    for (int i = 0; i < it.w; i++)
                        for (int j = 0; j < it.h; j++)
                        {
                            bool hanging = it.y + it.h >= Sim.Ceiling;
                            bool edge = hanging ? j == 0 : j == (int)Mathf.Ceil(it.h) - 1;
                            var r = Make("block_" + theme + (edge ? "_top" : "_fill"), world, new Vector2(it.x + i + 0.5f, it.y + j + 0.5f), 1, 1, 1);
                            r.flipY = hanging;
                        }
                    break;
                case Kind.Spike:
                case Kind.SpikeDown:
                    var spike = Make("spike_" + theme, world, cell, 1, 1, 5);
                    spike.flipY = it.kind == Kind.SpikeDown;
                    Glow(cell, 1.7f, accent, 4, false);
                    break;
                case Kind.Orb:
                case Kind.OrbPink:
                    var pos = new Vector2(it.x, it.y);
                    Color oc = it.kind == Kind.Orb ? new Color(1f, 0.9f, 0.2f) : new Color(1f, 0.25f, 0.8f);
                    Glow(pos, 2.8f, oc, 4, true);
                    var orb = Make(it.kind == Kind.Orb ? "orb_yellow" : "orb_pink", world, pos, 1.5f, 1.5f, 6);
                    spins.Add(new Spin { t = orb.transform, speed = 90 });
                    break;
                case Kind.Pad:
                    Make("jump_pad", world, new Vector2(it.x + 0.5f, it.y + 0.19f), 1f, 0.38f, 6);
                    Glow(new Vector2(it.x + 0.5f, it.y + 0.3f), 2f, Color.yellow, 4, true);
                    break;
                case Kind.PortalShip: Portal("portal_ship", it.x, new Color(0.25f, 0.85f, 1f), 2.4f); break;
                case Kind.PortalCube: Portal("portal_speed", it.x, new Color(1f, 0.25f, 0.85f), 2.4f); break;
                case Kind.PortalFlip:
                case Kind.PortalNormal: Portal("portal_gravity", it.x, new Color(1f, 0.8f, 0.2f), it.kind == Kind.PortalFlip ? 2.4f : 6.6f); break;
                case Kind.PortalFast:
                case Kind.PortalSlow: Portal("portal_speed", it.x, new Color(1f, 0.25f, 0.85f), 2.4f); break;
                case Kind.Chain:
                    for (float y = it.y; y < Sim.Ceiling; y += 3f)
                        Make("chain", world, new Vector2(it.x, y + 1.5f), 0.75f, 3f, -4, new Color(accent.r, accent.g, accent.b, 0.25f));
                    break;
                case Kind.Torch:
                    Make("torch", world, new Vector2(it.x, it.y), 1f, 1.5f, -3);
                    Glow(new Vector2(it.x, it.y + 0.3f), 3.5f, new Color(1f, 0.55f, 0.15f), -3, true);
                    break;
                case Kind.Saw:
                    var saw = Make("saw", world, new Vector2(it.x, it.y), 2.2f, 2.2f, -5, new Color(1f, 0.6f, 0.4f, 0.5f));
                    spins.Add(new Spin { t = saw.transform, speed = -60 });
                    break;
            }
        }

        void Portal(string sprite, float x, Color c, float y)
        {
            c.a = 0.6f;
            Make("beam", world, new Vector2(x, 4.5f), 1.8f, 9f, 3, c);
            c.a = 1f;
            Glow(new Vector2(x, y), 5f, c, 7, true);
            Make(sprite, world, new Vector2(x, y), 2.2f, 4f, 8);
        }

        // ---------- vòng chơi ----------

        NeonPlayerMark playerMark;

        void ResetRun()
        {
            // Đọc các ô chỉnh nhân vật trong Inspector (nếu Scene có Player dựng sẵn)
            if (playerMark == null) playerMark = FindFirstObjectByType<NeonPlayerMark>(FindObjectsInactive.Include);
            if (playerMark != null) playerMark.Apply();
            sim = checkpoint != null ? checkpoint.Clone() : new Sim(level);
            acc = 0; spin = 0; shake = 0; camY = 4f; pressQueued = false;
            if (player == null)
            {
                var mark = FindFirstObjectByType<NeonPlayerMark>(FindObjectsInactive.Include);
                if (mark != null && mark.art != null)
                {
                    player = mark.transform;
                    playerRenderer = mark.art;
                    playerArt = mark.art.transform;
                    playerGlow = mark.glow;
                    trail = player.GetComponent<TrailRenderer>();
                    if (trail == null) trail = player.gameObject.AddComponent<TrailRenderer>();
                    trail.sharedMaterial = material;
                    trail.time = 0.22f;
                    trail.startWidth = 0.55f;
                    trail.endWidth = 0f;
                    trail.sortingOrder = 8;
                }
                else
                {
                player = new GameObject("Player").transform;
                player.SetParent(transform, false);
                playerGlow = Make("glow", player, Vector2.zero, 2.4f, 2.4f, 9, new Color(0.3f, 0.9f, 1f, 0.5f));
                playerRenderer = Make(Skins[skin], player, Vector2.zero, 1, 1, 10);
                playerArt = playerRenderer.transform;
                trail = player.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = material;
                trail.time = 0.22f;
                trail.startWidth = 0.55f;
                trail.endWidth = 0f;
                trail.sortingOrder = 8;
                }
            }
            player.gameObject.SetActive(true);
            foreach (var b in bits) { b.life = 0; b.r.enabled = false; }
            Fit(playerRenderer, Skins[skin], 1, 1);
            playerRenderer.flipY = false;
            player.localPosition = new Vector3(sim.x, sim.y, 0);
            trail.Clear();
            Color head = level.fire ? new Color(1f, 0.75f, 0.15f, 0.9f) : new Color(1f, 0.35f, 0.9f, 0.9f);
            trail.startColor = head;
            trail.endColor = level.fire ? new Color(1f, 0.1f, 0.2f, 0f) : new Color(0.3f, 0.2f, 1f, 0f);
        }

        void StartLevel(int index)
        {
            Load(index);
            checkpoint = null;
            attempts = 1;
            Begin();
            PlaySong();
        }

        void Begin()
        {
            state = State.Playing;
            waitRelease = true;
        }

        // Bài nhạc dài hơn một lần chạy, nên chỉ phát lại từ đầu khi vào màn mới / chơi lại từ đầu.
        // Chết rồi thử lại thì nhạc cứ chạy tiếp.
        void PlaySong()
        {
            music.Stop();
            music.clip = songClips[songIndex];
            music.time = 0;
            music.Play();
        }

        void Pause()
        {
            if (state != State.Playing) return;
            state = State.Paused;
            music.Pause();
        }

        void RestartFromBeginning()
        {
            checkpoint = null; attempts++;
            ResetRun(); Begin(); PlaySong();
        }

        void ExitToMenu()
        {
            if (state == State.Paused) { SaveBest(); Submit(false); }
            ToMenu();
        }

        void ToMenu()
        {
            state = State.Menu;
            checkpoint = null;
            music.Stop();
            ResetRun();
        }

        const float UiW = 1280f, UiH = 720f;

        void UiTransform(out float scale, out float ox, out float oy)
        {
            scale = Mathf.Min(Screen.width / UiW, Screen.height / UiH);
            ox = (Screen.width - UiW * scale) / 2;
            oy = (Screen.height - UiH * scale) / 2;
        }

        // Nút Pause bám đúng góc phải trên của cửa sổ game, dù cửa sổ rộng hay hẹp.
        Rect PauseRect
        {
            get
            {
                float sc, ox, oy;
                UiTransform(out sc, out ox, out oy);
                float right = (Screen.width - ox) / sc, top = -oy / sc;
                return new Rect(right - 88, top + 14, 72, 60);
            }
        }

        // mouse: toạ độ màn hình (gốc ở góc dưới trái). Trả về true nếu đang trỏ vào nút Pause.
        bool OnPauseButton(Vector2 mouse)
        {
            float sc, ox, oy;
            UiTransform(out sc, out ox, out oy);
            var g = new Vector2((mouse.x - ox) / sc, ((Screen.height - mouse.y) - oy) / sc);
            var pr = PauseRect;
            var r = new Rect(pr.x - 12, pr.y - 12, pr.width + 24, pr.height + 24);
            return r.Contains(g);
        }

        void ReadInput(out bool held, out bool pressed, out bool escape)
        {
            held = pressed = escape = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            if (k != null)
            {
                held = k.spaceKey.isPressed || k.upArrowKey.isPressed;
                pressed = k.spaceKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame;
                escape = k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
            }
            if (m != null)
            {
                if (!OnPauseButton(m.position.ReadValue()))
                {
                    held |= m.leftButton.isPressed;
                    pressed |= m.leftButton.wasPressedThisFrame;
                }
            }
#else
            bool pause = OnPauseButton(Input.mousePosition);
            held = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow) || (!pause && Input.GetMouseButton(0));
            pressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || (!pause && Input.GetMouseButtonDown(0));
            escape = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
        }

        void Update()
        {
            bool held, pressed, escape;
            ReadInput(out held, out pressed, out escape);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (escape)
            {
                if (state == State.Playing) Pause();
                else if (state == State.Paused) Resume();
                else if (state == State.Board) CloseBoard();
            }

            if (state == State.Playing)
            {
                if (waitRelease) { if (!held) waitRelease = false; held = pressed = false; }
                pressQueued |= pressed;
                acc += dt * ModeSpeed[mode];
                while (acc >= Sim.Step && !sim.dead && !sim.won)
                {
                    sim.Tick(held, pressQueued);
                    pressQueued = false;
                    acc -= Sim.Step;
                    if (mode == 0 && sim.x > (checkpoint != null ? checkpoint.x : 0) + 30f && sim.SafeSpot())
                    {
                        checkpoint = sim.Clone();
                        for (int i = 0; i < 25; i++)
                            Emit(new Vector2(sim.x, sim.y), Random.insideUnitCircle * 6f, 0.6f, 0.25f, new Color(0.4f, 1f, 0.4f), 0);
                    }
                }
                Animate(dt);
                if (sim.dead) Die();
                else if (sim.won) Win();
            }
            else if (state == State.Dead)
            {
                deadTime -= dt;
                if (deadTime <= 0) { attempts++; ResetRun(); Begin(); if (!music.isPlaying) PlaySong(); }
            }

            if (state != State.Paused)
            {
                UpdateBits(dt);
                foreach (var s in spins) s.t.Rotate(0, 0, s.speed * dt);
                float beat = 1f + 0.12f * Mathf.Sin(Time.time * 7.8f);
                foreach (var p in pulses) p.t.localScale = Vector3.one * (p.size * beat);
                for (int i = 0; i < waves.Count; i++)
                {
                    var v = waves[i].localPosition;
                    v.y = -1.9f + Mathf.Sin(Time.time * 2.5f + i * 0.9f) * 0.12f;
                    waves[i].localPosition = v;
                }
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            player.localPosition = new Vector3(sim.x, sim.y, 0);

            float targetY = Mathf.Clamp(sim.y + 1.5f, 3.6f, 4.3f);
            camY = Mathf.Lerp(camY, targetY, 1f - Mathf.Exp(-4f * dt));
            shake = Mathf.Max(0, shake - dt);
            Vector2 jitter = state == State.Paused ? Vector2.zero : Random.insideUnitCircle * shake * 0.5f;
            float camX = sim.x + 4.5f;
            camT.position = new Vector3(camX + jitter.x, camY + jitter.y, -10);

            float scroll = state == State.Menu ? Time.time * 3f : camX;
            float[] factor = { 0f, 0.2f, 0.5f };
            for (int i = 0; i < 3; i++)
            {
                float offset = Mathf.Repeat(scroll * factor[i], 22f);
                for (int j = 0; j < 3; j++)
                    background[i, j].position = new Vector3(camX - offset + (j - 1) * 22f + (i == 0 ? 0 : 11f), camY, 0);
            }
        }

        void Animate(float dt)
        {
            if (sim.ship)
            {
                Fit(playerRenderer, "ship", 1.5f, 1.05f);
                playerRenderer.flipY = sim.g < 0;
                playerArt.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(sim.vy * 4f, -35f, 35f));
                Emit(new Vector2(sim.x - 0.7f, sim.y), new Vector2(-4f, Random.Range(-1f, 1f)), 0.35f, 0.3f, new Color(1f, 0.6f, 0.15f), 0);
            }
            else
            {
                Fit(playerRenderer, Skins[skin], 1, 1);
                if (sim.grounded)
                {
                    spin = Mathf.MoveTowardsAngle(spin, Mathf.Round(spin / 90f) * 90f, 900f * dt);
                    Emit(new Vector2(sim.x - 0.5f, sim.y - 0.4f * sim.g), new Vector2(Random.Range(-4f, -1f), Random.Range(0f, 1.5f) * sim.g), 0.3f, 0.2f, new Color(0.5f, 0.95f, 1f), 0);
                }
                else
                {
                    spin -= 415f * dt * sim.g;
                    Emit(new Vector2(sim.x - 0.3f, sim.y), Vector2.zero, 0.22f, 0.35f, new Color(1f, 0.35f, 0.85f, 0.7f), 0);
                }
                playerArt.localRotation = Quaternion.Euler(0, 0, spin);
            }
            if (Random.value < dt * 40f)
                Emit(new Vector2(sim.x + Random.Range(-3f, 14f), Random.Range(0f, 8f)), new Vector2(-1f, 0.6f), 1.5f, 0.12f,
                     level.fire ? new Color(1f, 0.6f, 0.2f, 0.8f) : new Color(0.6f, 0.8f, 1f, 0.8f), 0);
        }

        void Die()
        {
            state = State.Dead; deadTime = 0.8f; shake = 0.45f;
            sfx.PlayOneShot(boom, 0.7f);
            SaveBest(); Submit(false);
            player.gameObject.SetActive(false);
            for (int i = 0; i < 45; i++)
                Emit(new Vector2(sim.x, sim.y), Random.insideUnitCircle * 11f, Random.Range(0.4f, 0.8f), Random.Range(0.15f, 0.4f),
                     Color.HSVToRGB(Random.value, 0.8f, 1f), 18f);
        }

        void Win()
        {
            state = State.Won;
            music.Stop(); sfx.PlayOneShot(ding, 0.8f);
            SaveBest();
            lastRank = Submit(true);
        }

        void Resume() { state = State.Playing; waitRelease = true; music.UnPause(); }

        void Emit(Vector2 pos, Vector2 vel, float life, float size, Color color, float gravity)
        {
            var b = bits[nextBit];
            nextBit = (nextBit + 1) % bits.Length;
            b.v = vel; b.life = b.max = life; b.size = size; b.gravity = gravity;
            b.r.color = color; b.r.enabled = true;
            b.t.position = pos;
        }

        void UpdateBits(float dt)
        {
            foreach (var b in bits)
            {
                if (b.life <= 0) continue;
                b.life -= dt;
                if (b.life <= 0) { b.r.enabled = false; continue; }
                b.v.y -= b.gravity * dt;
                b.t.position += (Vector3)(b.v * dt);
                float s = b.size * (b.life / b.max) / b.r.sprite.bounds.size.x;
                b.t.localScale = new Vector3(s, s, 1);
            }
        }

        int Percent { get { return Mathf.Clamp(Mathf.FloorToInt(sim.x / level.length * 100f), 0, 100); } }
        int Best(int i) { return PlayerPrefs.GetInt("nd_best" + i + "_" + mode, 0); }
        void SaveBest()
        {
            int p = sim.won ? 100 : Percent;
            if (p > Best(levelIndex)) { PlayerPrefs.SetInt("nd_best" + levelIndex + "_" + mode, p); PlayerPrefs.Save(); }
        }

        // ---------- bảng xếp hạng (lưu máy, mỗi màn + mỗi độ khó một bảng) ----------

        class Rec { public string name; public int pct, tries; public bool won; public float time; }

        static string CleanName(string n)
        {
            if (n == null) n = "";
            n = n.Replace("|", "").Replace(";", "").Replace("\n", "").Replace("\r", "").Trim();
            if (n.Length > 12) n = n.Substring(0, 12).Trim();
            return n.Length == 0 ? "Người chơi" : n;
        }

        // Người thắng xếp trước (ít lần thử hơn, rồi nhanh hơn). Chưa thắng xếp theo % xa nhất.
        static int RankOrder(Rec a, Rec b)
        {
            if (a.won != b.won) return a.won ? -1 : 1;
            int c;
            if (a.won)
            {
                c = a.tries.CompareTo(b.tries); if (c != 0) return c;
                c = a.time.CompareTo(b.time); if (c != 0) return c;
            }
            else
            {
                c = b.pct.CompareTo(a.pct); if (c != 0) return c;
            }
            return string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase);
        }

        static string BoardKey(int level, int m) { return "nd_board_" + level + "_" + m; }

        static List<Rec> LoadBoard(int level, int m)
        {
            var list = new List<Rec>();
            string raw = PlayerPrefs.GetString(BoardKey(level, m), "");
            foreach (var row in raw.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var f = row.Split('|');
                if (f.Length < 5) continue;
                int pct, tries; float time;
                if (!int.TryParse(f[1], out pct)) continue;
                if (!int.TryParse(f[3], out tries)) continue;
                if (!float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out time)) continue;
                list.Add(new Rec { name = f[0], pct = pct, won = f[2] == "1", tries = tries, time = time });
            }
            list.Sort(RankOrder);
            return list;
        }

        static void SaveBoard(int level, int m, List<Rec> list)
        {
            var parts = new List<string>();
            foreach (var r in list)
                parts.Add(r.name + "|" + r.pct + "|" + (r.won ? "1" : "0") + "|" + r.tries + "|" + r.time.ToString("0.00", CultureInfo.InvariantCulture));
            PlayerPrefs.SetString(BoardKey(level, m), string.Join(";", parts.ToArray()));
            PlayerPrefs.Save();
        }

        // Ghi kết quả của người chơi hiện tại. Trả về hạng (1 = nhất), 0 nếu không vào top 20.
        int Submit(bool won)
        {
            int p = won ? 100 : Percent;
            string n = CleanName(playerName);
            var list = LoadBoard(levelIndex, mode);
            Rec r = list.Find(x => string.Equals(x.name, n, System.StringComparison.OrdinalIgnoreCase));
            if (r == null)
            {
                if (!won && p <= 0) return 0;
                r = new Rec { name = n };
                list.Add(r);
            }
            bool changed = false;
            if (p > r.pct) { r.pct = p; changed = true; }
            if (won)
            {
                float t = sim.Time;
                if (!r.won || attempts < r.tries || (attempts == r.tries && t < r.time))
                { r.won = true; r.tries = attempts; r.time = t; changed = true; }
            }
            list.Sort(RankOrder);
            if (!changed) return list.IndexOf(r) + 1;
            if (list.Count > 20) list.RemoveRange(20, list.Count - 20);
            SaveBoard(levelIndex, mode, list);
            return list.IndexOf(r) + 1;
        }

        void OpenBoard(State from)
        {
            boardReturn = from;
            boardLevel = levelIndex;
            boardMode = mode;
            state = State.Board;
        }

        void CloseBoard() { state = boardReturn; }

        // ---------- âm thanh tự tạo ----------

        static AudioClip Song(int index)
        {
            const int rate = 44100;
            float beat = 60f / new[] { 128f, 140f, 120f, 150f }[index];
            int[][] all =
            {
                new[] { 0, 7, 12, 7, 3, 10, 15, 10, -2, 5, 10, 5, 5, 12, 17, 12 },
                new[] { 0, 12, 3, 0, 5, 3, 0, 10, -4, 8, 0, -4, -2, 10, 2, 7 },
                new[] { 12, 16, 19, 24, 19, 16, 14, 17, 21, 17, 14, 9, 12, 7, 4, 7 },
                new[] { 0, 0, 12, 0, 1, 1, 13, 1, 0, 0, 15, 12, 8, 7, 5, 1 }
            };
            int[] notes = all[index];
            int n = (int)(rate * beat * 16);
            var data = new float[n];
            var rng = new System.Random(index + 1);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float inBeat = (t % beat) / beat;
                float half = (t % (beat / 2)) / (beat / 2);
                int step = (int)(t / (beat / 2));
                float lead = 220f * Mathf.Pow(2f, notes[step % notes.Length] / 12f);
                float bass = 55f * Mathf.Pow(2f, notes[(step / 8) * 4 % notes.Length] / 12f);
                float kick = Mathf.Sin(2 * Mathf.PI * (50f * inBeat * beat + 12f * (1 - Mathf.Exp(-inBeat * 12f)))) * Mathf.Exp(-inBeat * 7f);
                float square = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * lead * t)) * Mathf.Exp(-half * 4f);
                float low = Mathf.Sin(2 * Mathf.PI * bass * t) * Mathf.Min(1f, inBeat * 3f);
                float hat = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-half * 20f) * (step % 2);
                data[i] = Mathf.Clamp(kick * 0.6f + square * 0.12f + low * 0.25f + hat * 0.1f, -1f, 1f);
            }
            var clip = AudioClip.Create("song" + index, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Noise()
        {
            var data = new float[22050];
            var rng = new System.Random(3);
            for (int i = 0; i < data.Length; i++)
                data[i] = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-i / 4000f);
            var clip = AudioClip.Create("boom", data.Length, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Tone()
        {
            var data = new float[44100];
            float[] f = { 523f, 659f, 784f, 1047f };
            for (int i = 0; i < data.Length; i++)
            {
                int k = Mathf.Min(3, i / 6000);
                data[i] = Mathf.Sin(2 * Mathf.PI * f[k] * i / 44100f) * 0.5f * (1 - i / (float)data.Length);
            }
            var clip = AudioClip.Create("ding", data.Length, 1, 44100, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- giao diện ----------

        void Styles()
        {
            if (title != null) return;
            pixel = Texture2D.whiteTexture;
            title = new GUIStyle(GUI.skin.label) { fontSize = 84, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            label = new GUIStyle(title) { fontSize = 30 };
            small = new GUIStyle(title) { fontSize = 20, fontStyle = FontStyle.Normal };
            button = new GUIStyle(label) { fontSize = 28 };
            heading = new GUIStyle(title) { fontSize = 48, wordWrap = false };
            songStyle = new GUIStyle(label) { fontSize = 26, wordWrap = false };
            left = new GUIStyle(small) { fontSize = 24, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            field.normal.textColor = field.focused.textColor = field.hover.textColor = Color.white;
            title.normal.textColor = label.normal.textColor = small.normal.textColor = button.normal.textColor = Color.white;
            heading.normal.textColor = songStyle.normal.textColor = left.normal.textColor = Color.white;
        }

        void Fill(Rect r, Color c, bool rounded)
        {
            GUI.DrawTexture(r, pixel, ScaleMode.StretchToFill, true, 0, c, 0, rounded ? 14 : 0);
        }

        void Text(Rect r, string s, GUIStyle style, Color c)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), s, style);
            style.normal.textColor = c;
            GUI.Label(r, s, style);
            style.normal.textColor = old;
        }

        bool Button(Rect r, string s, Color c)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Rect o = hover ? new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8) : r;
            Fill(o, c, true);
            Fill(new Rect(o.x + 5, o.y + 5, o.width - 10, o.height - 10), new Color(0.07f, 0.04f, 0.18f, hover ? 0.8f : 0.95f), true);
            Text(o, s, button, Color.white);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // Nút tạm dừng: hai gạch đứng, luôn nằm góc phải trên.
        bool PauseButton(Rect r, Color c)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Rect o = hover ? new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8) : r;
            Fill(o, c, true);
            Fill(new Rect(o.x + 5, o.y + 5, o.width - 10, o.height - 10), new Color(0.07f, 0.04f, 0.18f, hover ? 0.8f : 0.95f), true);
            float cx = o.x + o.width / 2, cy = o.y + o.height / 2;
            Fill(new Rect(cx - 15, cy - 15, 10, 30), Color.white, false);
            Fill(new Rect(cx + 5, cy - 15, 10, 30), Color.white, false);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        static string Seconds(float t) { return t.ToString("0.0", CultureInfo.InvariantCulture) + " s"; }

        void DrawBoard(Color cyan, Color pink, Color orange, Color green)
        {
            Color[] modeColor = { green, orange, new Color(1f, 0.15f, 0.2f) };
            Fill(new Rect(-3000, -3000, 7280, 6720), new Color(0, 0, 0, 0.45f), false);
            Fill(new Rect(170, 20, 940, 680), new Color(0.03f, 0.01f, 0.1f, 0.95f), true);
            Text(new Rect(170, 28, 940, 64), "BẢNG XẾP HẠNG", heading, cyan);

            for (int i = 0; i < LevelNames.Length; i++)
            {
                var r = new Rect(200 + i * 450, 100, 440, 54);
                if (i == boardLevel) Fill(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), Color.white, true);
                if (Button(r, "MÀN " + (i + 1) + "  •  " + LevelNames[i], i == 0 ? cyan : orange)) boardLevel = i;
            }
            for (int i = 0; i < Modes.Length; i++)
            {
                var r = new Rect(200 + i * 300, 170, 290, 46);
                if (i == boardMode) Fill(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), Color.white, true);
                if (Button(r, Modes[i], modeColor[i])) boardMode = i;
            }

            var dim = new Color(1, 1, 1, 0.6f);
            Text(new Rect(210, 228, 60, 30), "#", left, dim);
            Text(new Rect(280, 228, 280, 30), "TÊN", left, dim);
            Text(new Rect(580, 228, 200, 30), "KẾT QUẢ", left, dim);
            Text(new Rect(790, 228, 140, 30), "LẦN THỬ", left, dim);
            Text(new Rect(940, 228, 150, 30), "THỜI GIAN", left, dim);

            var list = LoadBoard(boardLevel, boardMode);
            string me = CleanName(playerName);
            Color[] medal = { new Color(1f, 0.85f, 0.2f), new Color(0.8f, 0.85f, 0.95f), new Color(0.9f, 0.55f, 0.25f) };
            for (int i = 0; i < 8 && i < list.Count; i++)
            {
                var rec = list[i];
                float y = 262 + i * 46;
                bool mine = string.Equals(rec.name, me, System.StringComparison.OrdinalIgnoreCase);
                Fill(new Rect(190, y, 900, 42), mine ? new Color(0.2f, 0.9f, 1f, 0.2f) : new Color(1, 1, 1, i % 2 == 0 ? 0.07f : 0.03f), true);
                Color rc = i < 3 ? medal[i] : Color.white;
                Text(new Rect(210, y, 60, 42), (i + 1).ToString(), left, rc);
                Text(new Rect(280, y, 290, 42), rec.name, left, mine ? cyan : Color.white);
                Text(new Rect(580, y, 200, 42), rec.won ? "THẮNG" : rec.pct + "%", left, rec.won ? green : Color.white);
                Text(new Rect(790, y, 140, 42), rec.won ? rec.tries.ToString() : "-", left, Color.white);
                Text(new Rect(940, y, 150, 42), rec.won ? Seconds(rec.time) : "-", left, Color.white);
            }
            if (list.Count == 0)
                Text(new Rect(170, 380, 940, 40), "Chưa ai chơi màn này ở độ khó này.", small, dim);
            Text(new Rect(170, 606, 940, 28), "Hạng theo: thắng trước, ít lần thử hơn, rồi nhanh hơn. Chưa thắng: theo % xa nhất.", small, new Color(1, 1, 1, 0.5f));

            if (Button(new Rect(480, 640, 320, 52), "Quay lại", pink)) CloseBoard();
        }

        void OnGUI()
        {
            Styles();
            float scale, ox, oy;
            UiTransform(out scale, out ox, out oy);
            GUI.matrix = Matrix4x4.TRS(new Vector3(ox, oy, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            Color cyan = new Color(0.2f, 0.9f, 1f), pink = new Color(1f, 0.3f, 0.8f), orange = new Color(1f, 0.6f, 0.15f), green = new Color(0.4f, 1f, 0.4f);

            if (state == State.Menu)
            {
                Fill(new Rect(240, 14, 800, 692), new Color(0.03f, 0.01f, 0.1f, 0.82f), true);
                Text(new Rect(244, 26, 800, 100), "NEON DASH", title, pink);
                Text(new Rect(240, 22, 800, 100), "NEON DASH", title, cyan);

                for (int i = 0; i < Skins.Length; i++)
                {
                    var r = new Rect(470 + i * 122, 130, 96, 96);
                    Fill(r, i == skin ? Color.white : new Color(1, 1, 1, 0.15f), true);
                    Fill(new Rect(r.x + 5, r.y + 5, 86, 86), new Color(0.07f, 0.04f, 0.18f), true);
                    GUI.DrawTexture(new Rect(r.x + 16, r.y + 16, 64, 64), Get(Skins[i]).texture);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        skin = i; PlayerPrefs.SetInt("nd_skin", i);
                        Fit(playerRenderer, Skins[i], 1, 1);
                    }
                }

                // tên người chơi (hiện trên bảng xếp hạng) và nút bảng xếp hạng, hai bên hàng skin
                Text(new Rect(260, 132, 190, 24), "TÊN NGƯỜI CHƠI", small, new Color(1, 1, 1, 0.8f));
                var nameRect = new Rect(260, 162, 190, 50);
                if (Event.current.type == EventType.MouseDown && !nameRect.Contains(Event.current.mousePosition)) GUI.FocusControl(null);
                string typed = GUI.TextField(nameRect, playerName, 12, field);
                if (typed != playerName)
                {
                    playerName = typed.Replace("|", "").Replace(";", "");
                    PlayerPrefs.SetString("nd_name", playerName);
                }
                if (Button(new Rect(830, 150, 190, 66), "XẾP HẠNG", orange)) OpenBoard(State.Menu);

                Text(new Rect(240, 236, 800, 36), "ĐỘ KHÓ", label, Color.white);
                Color[] modeColor = { green, orange, new Color(1f, 0.15f, 0.2f) };
                for (int i = 0; i < Modes.Length; i++)
                {
                    var r = new Rect(310 + i * 225, 278, 210, 62);
                    if (i == mode) Fill(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), Color.white, true);
                    if (Button(r, Modes[i], modeColor[i])) { mode = i; PlayerPrefs.SetInt("nd_mode", i); }
                }
                string[] tips = { "Chậm hơn, có điểm lưu giữa màn", "Tốc độ chuẩn, chết là chơi lại từ đầu", "Nhanh hơn 25%, chết là chơi lại từ đầu" };
                Text(new Rect(240, 346, 800, 30), tips[mode], small, modeColor[mode]);

                Text(new Rect(240, 384, 800, 36), "NHẠC  (" + (songIndex + 1) + "/" + songNames.Count + ")", label, Color.white);
                int step = 0;
                if (Button(new Rect(310, 426, 80, 58), "<", pink)) step = -1;
                if (Button(new Rect(890, 426, 80, 58), ">", pink)) step = 1;
                if (step != 0)
                {
                    songIndex = (songIndex + step + songNames.Count) % songNames.Count;
                    PlayerPrefs.SetString("nd_songname", songNames[songIndex]);
                    music.clip = songClips[songIndex]; music.Play();
                }
                Fill(new Rect(405, 426, 470, 58), new Color(1, 1, 1, 0.1f), true);
                Text(new Rect(405, 426, 470, 58), songNames[songIndex], songStyle, Color.white);

                if (Button(new Rect(310, 508, 320, 135), "MÀN 1\nĐêm Tím\nKỷ lục " + Best(0) + "%", cyan)) StartLevel(0);
                if (Button(new Rect(650, 508, 320, 135), "MÀN 2\nLò Lửa\nKỷ lục " + Best(1) + "%", orange)) StartLevel(1);
                Text(new Rect(240, 660, 800, 30), "Space / ↑ / Chuột trái: nhảy (giữ để bay)  •  Esc hoặc P: tạm dừng", small, new Color(1, 1, 1, 0.8f));
                return;
            }

            if (state == State.Board)
            {
                DrawBoard(cyan, pink, orange, green);
                return;
            }

            float p = Mathf.Clamp01(sim.x / level.length);
            Fill(new Rect(390, 22, 500, 22), new Color(0, 0, 0, 0.6f), true);
            if (p > 0.03f) Fill(new Rect(394, 26, 492 * p, 14), level.fire ? orange : cyan, true);
            Text(new Rect(895, 14, 100, 40), Percent + "%", label, Color.white);
            Text(new Rect(20, 14, 240, 40), "Lần thử: " + attempts, label, Color.white);

            if (state == State.Playing && PauseButton(PauseRect, pink)) Pause();

            if (state == State.Paused)
            {
                Fill(new Rect(-3000, -3000, 7280, 6720), new Color(0, 0, 0, 0.45f), false);
                Fill(new Rect(390, 190, 500, 360), new Color(0.03f, 0.01f, 0.1f, 0.94f), true);
                Text(new Rect(390, 210, 500, 70), "TẠM DỪNG", label, cyan);
                if (Button(new Rect(490, 295, 300, 65), "Chơi tiếp", green)) Resume();
                if (Button(new Rect(490, 375, 300, 65), "Chơi lại", orange)) RestartFromBeginning();
                if (Button(new Rect(490, 455, 300, 65), "Thoát ra Menu", pink)) ExitToMenu();
            }
            else if (state == State.Won)
            {
                Fill(new Rect(340, 120, 600, 560), new Color(0.03f, 0.01f, 0.1f, 0.94f), true);
                Text(new Rect(340, 135, 600, 110), "THẮNG!", title, new Color(1f, 0.9f, 0.2f));
                Text(new Rect(340, 250, 600, 40), "Hoàn thành sau " + attempts + " lần thử  •  " + Seconds(sim.Time), label, Color.white);
                string rankText = lastRank > 0 ? "Hạng " + lastRank + " • Màn " + (levelIndex + 1) + " • " + Modes[mode] : "Chưa vào top 20 • Màn " + (levelIndex + 1) + " • " + Modes[mode];
                Text(new Rect(340, 292, 600, 36), rankText, small, lastRank == 1 ? new Color(1f, 0.85f, 0.2f) : cyan);
                float by = 345;
                if (levelIndex == 0) { if (Button(new Rect(470, by, 340, 60), "Màn tiếp theo", green)) StartLevel(1); by += 75; }
                if (Button(new Rect(470, by, 340, 60), "Chơi lại", orange)) StartLevel(levelIndex); by += 75;
                if (Button(new Rect(470, by, 340, 60), "Xếp hạng", cyan)) OpenBoard(State.Won); by += 75;
                if (Button(new Rect(470, by, 340, 60), "Menu", pink)) ToMenu();
            }
        }
    }
}
