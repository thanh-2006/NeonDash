using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonDash
{
    // Menu NeonDash > Dựng màn chơi vào Scene:
    // biến màn chơi + nhân vật (trước đây chỉ sinh ra bằng code lúc bấm Play) thành object thật trong Scene.
    public static class NeonSceneBuilder
    {
        const string Dir = "Assets/NeonDash/Resources/NeonDash/";
        const string MatPath = Dir + "NeonSprite.mat";
        static Material mat;

        [MenuItem("NeonDash/Dựng màn chơi vào Scene")]
        public static void BuildScene()
        {
            var oldRoots = Object.FindObjectsByType<NeonLevelRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (oldRoots.Length > 0)
            {
                if (!EditorUtility.DisplayDialog("NeonDash",
                    "Scene đã có màn chơi. Dựng lại sẽ xóa màn cũ và mọi chỉnh sửa của bạn. Tiếp tục?", "Dựng lại", "Hủy"))
                    return;
            }

            EditorUtility.DisplayProgressBar("NeonDash", "Chuẩn bị hình ảnh...", 0.1f);
            try
            {
                PrepareTextures();
                mat = GetMaterial();
                RemoveOld();

                EditorUtility.DisplayProgressBar("NeonDash", "Dựng màn Đêm Tím...", 0.4f);
                BuildLevel(0);
                EditorUtility.DisplayProgressBar("NeonDash", "Dựng màn Lò Lửa...", 0.7f);
                var second = BuildLevel(1);
                second.SetActive(false); // hai màn chồng nhau nên chỉ hiện màn 1; bật màn 2 bằng ô tick trong Inspector

                var player = BuildPlayer();
                SetupCamera();

                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Selection.activeGameObject = player;
                if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            }
            finally { EditorUtility.ClearProgressBar(); }

            EditorUtility.DisplayDialog("NeonDash",
                "Xong! Màn chơi và nhân vật đã nằm trong Scene.\nBấm Ctrl+S để lưu Scene.", "OK");
        }

        [MenuItem("NeonDash/Xóa màn chơi khỏi Scene")]
        public static void ClearScene()
        {
            RemoveOld();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        static void RemoveOld()
        {
            foreach (var r in Object.FindObjectsByType<NeonLevelRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(r.gameObject);
            foreach (var p in Object.FindObjectsByType<NeonPlayerMark>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(p.gameObject);
        }

        // ---------- hình ảnh ----------

        // Đổi các png thành Sprite: 1 ô = 1 đơn vị (pixels per unit = chiều rộng ảnh), mesh FullRect.
        // Giống hệt cách game từng tạo Sprite bằng code.
        static void PrepareTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/NeonDash/Resources/NeonDash" }))
                SetupTexture(AssetDatabase.GUIDToAssetPath(guid));
        }

        static void SetupTexture(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            bool dirty = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
            if (dirty) imp.SaveAndReimport();

            imp = AssetImporter.GetAtPath(path) as TextureImporter;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(settings);
                imp.SaveAndReimport();
            }

            imp = AssetImporter.GetAtPath(path) as TextureImporter;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null && !Mathf.Approximately(imp.spritePixelsPerUnit, sprite.rect.width))
            {
                imp.spritePixelsPerUnit = sprite.rect.width;
                imp.SaveAndReimport();
            }
        }

        static Material GetMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, MatPath);
            return m;
        }

        static Sprite Spr(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + name + ".png");
            if (s == null) throw new System.Exception("Thiếu hình: " + name + ".png");
            return s;
        }

        // ---------- dựng object ----------

        static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        // Một hình có kích thước w x h (đơn vị thế giới), vị trí local là tâm hình.
        static SpriteRenderer Art(string sprite, Transform parent, string name, Vector2 pos, float w, float h, int order, Color? tint = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = mat;
            r.sprite = Spr(sprite);
            r.sortingOrder = order;
            r.color = tint ?? Color.white;
            var size = r.sprite.bounds.size;
            go.transform.localScale = new Vector3(w / size.x, h / size.y, 1);
            return r;
        }

        // Hình lát gạch lặp lại, vừa khít w x h ô.
        static SpriteRenderer Tiled(string sprite, Transform parent, string name, Vector2 pos, float w, float h, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = mat;
            r.sprite = Spr(sprite);
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            r.size = new Vector2(w, h);
            r.sortingOrder = order;
            return r;
        }

        static void Glow(Transform parent, Vector2 pos, float size, Color c, int order, bool pulse)
        {
            c.a = 0.55f;
            var r = Art("glow", parent, "Glow", pos, size, size, order, c);
            if (pulse) r.gameObject.AddComponent<NeonAnim>().type = NeonAnim.AnimType.Pulse;
        }

        static void Spin(SpriteRenderer r, float speed)
        {
            var a = r.gameObject.AddComponent<NeonAnim>();
            a.type = NeonAnim.AnimType.Spin;
            a.speed = speed;
        }

        static GameObject BuildLevel(int index)
        {
            var l = Level.Make(index);
            string theme = l.fire ? "fire" : "blue";
            Color accent = l.fire ? new Color(1f, 0.55f, 0.1f) : new Color(0.2f, 0.85f, 1f);

            var root = new GameObject("Level" + (index + 1) + " - " + l.name);
            Undo.RegisterCreatedObjectUndo(root, "Dựng màn chơi");
            var lr = root.AddComponent<NeonLevelRoot>();
            lr.index = index; lr.levelName = l.name; lr.fire = l.fire; lr.length = l.length;
            var rt = root.transform;

            // nền đất, trần
            var ground = Group(rt, "Dat va tran");
            float x0 = -12f, width = l.length + 36f;
            float cx = x0 + width / 2f;
            Tiled("block_" + theme + "_top", ground, "San (mat tren)", new Vector2(cx, -0.5f), width, 1, 0);
            Tiled("block_" + theme + "_fill", ground, "San (than)", new Vector2(cx, -1.5f), width, 1, 0);
            var roof = Tiled("block_" + theme + "_top", ground, "Tran", new Vector2(cx, Sim.Ceiling + 0.5f), width, 1, 0);
            roof.flipY = true;

            // sóng nước / dung nham
            var waves = Group(rt, "Song");
            Color liquid = l.fire ? new Color(1f, 0.42f, 0.04f, 1f) : new Color(0.08f, 0.45f, 1f, 0.9f);
            for (int x = -12; x < l.length + 24; x += 4)
            {
                var w = Art("wave", waves, "Song", new Vector2(x, -1.9f), 4.05f, 1.5f, 15, liquid);
                w.gameObject.AddComponent<NeonAnim>().type = NeonAnim.AnimType.Wave;
            }

            // trang trí nền
            var deco = Group(rt, "Trang tri");
            Random.InitState(index + 5);
            for (int x = 0; x < l.length; x += 6)
                Glow(deco, new Vector2(x + Random.value * 5, -1.4f + Random.value * 0.4f), 3f, accent, 16, true);
            for (int x = 12; x < l.length; x += 13)
            {
                float y = 7.6f + Random.value * 0.7f;
                if (l.fire) Art("crusher", deco, "May dap", new Vector2(x, y), 2.4f, 3.2f, -6, new Color(0.9f, 0.8f, 0.85f, 0.9f));
                else Art("hang_blue", deco, "Cot treo", new Vector2(x, y), 1.5f, 3f, -6, new Color(1f, 1f, 1f, 0.85f));
            }
            for (int x = 3; x < l.length; x += 9)
                Art("beam", deco, "Tia sang", new Vector2(x + Random.value * 4, 4.5f), 0.5f + Random.value, 11f, -8, new Color(accent.r, accent.g, accent.b, 0.35f));

            // vạch đích: kéo object Finish để đổi điểm về đích
            var fin = new GameObject("Finish");
            fin.transform.SetParent(rt, false);
            fin.transform.position = new Vector3(l.length, 0, 0);
            Art("finish_line", fin.transform, "Tren", new Vector2(0, 2f), 1f, 4f, 5);
            Art("finish_line", fin.transform, "Duoi", new Vector2(0, 6f), 1f, 4f, 5);

            // vật thể của màn chơi
            var groups = new Dictionary<string, Transform>();
            foreach (var it in l.items)
            {
                string gname = GroupName(it.kind);
                Transform g;
                if (!groups.TryGetValue(gname, out g)) { g = Group(rt, gname); groups[gname] = g; }
                BuildItem(it, g, theme, accent);
            }
            return root;
        }

        static string GroupName(Kind k)
        {
            switch (k)
            {
                case Kind.Block: return "Khoi";
                case Kind.Spike:
                case Kind.SpikeDown: return "Gai";
                case Kind.Orb:
                case Kind.OrbPink: return "Orb";
                case Kind.Pad: return "Be nhun";
                case Kind.PortalShip:
                case Kind.PortalCube:
                case Kind.PortalFlip:
                case Kind.PortalNormal:
                case Kind.PortalFast:
                case Kind.PortalSlow: return "Cong";
                default: return "Xich - Duoc - Luoi cua";
            }
        }

        static void BuildItem(Item it, Transform parent, string theme, Color accent)
        {
            var go = new GameObject(it.kind + " x=" + it.x);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(it.x, it.y, 0);
            var ni = go.AddComponent<NeonItem>();
            ni.kind = it.kind; ni.w = it.w; ni.h = it.h;
            var t = go.transform;

            switch (it.kind)
            {
                case Kind.Block:
                    Tiled("block_" + theme + "_top", t, "Top", Vector2.zero, 1, 1, 1);
                    Tiled("block_" + theme + "_fill", t, "Fill", Vector2.zero, 1, 1, 1);
                    ni.RefreshBlock();
                    break;
                case Kind.Spike:
                case Kind.SpikeDown:
                    var spike = Art("spike_" + theme, t, "Art", new Vector2(0.5f, 0.5f), 1, 1, 5);
                    spike.flipY = it.kind == Kind.SpikeDown;
                    Glow(t, new Vector2(0.5f, 0.5f), 1.7f, accent, 4, false);
                    break;
                case Kind.Orb:
                case Kind.OrbPink:
                    Color oc = it.kind == Kind.Orb ? new Color(1f, 0.9f, 0.2f) : new Color(1f, 0.25f, 0.8f);
                    Glow(t, Vector2.zero, 2.8f, oc, 4, true);
                    Spin(Art(it.kind == Kind.Orb ? "orb_yellow" : "orb_pink", t, "Art", Vector2.zero, 1.5f, 1.5f, 6), 90f);
                    break;
                case Kind.Pad:
                    Art("jump_pad", t, "Art", new Vector2(0.5f, 0.19f), 1f, 0.38f, 6);
                    Glow(t, new Vector2(0.5f, 0.3f), 2f, Color.yellow, 4, true);
                    break;
                case Kind.PortalShip: Portal(t, "portal_ship", new Color(0.25f, 0.85f, 1f), 2.4f - it.y); break;
                case Kind.PortalCube: Portal(t, "portal_speed", new Color(1f, 0.25f, 0.85f), 2.4f - it.y); break;
                case Kind.PortalFlip: Portal(t, "portal_gravity", new Color(1f, 0.8f, 0.2f), 2.4f - it.y); break;
                case Kind.PortalNormal: Portal(t, "portal_gravity", new Color(1f, 0.8f, 0.2f), 6.6f - it.y); break;
                case Kind.PortalFast:
                case Kind.PortalSlow: Portal(t, "portal_speed", new Color(1f, 0.25f, 0.85f), 2.4f - it.y); break;
                case Kind.Chain:
                    for (float y = it.y; y < Sim.Ceiling; y += 3f)
                        Art("chain", t, "Xich", new Vector2(0, y + 1.5f - it.y), 0.75f, 3f, -4, new Color(accent.r, accent.g, accent.b, 0.25f));
                    break;
                case Kind.Torch:
                    Art("torch", t, "Art", Vector2.zero, 1f, 1.5f, -3);
                    Glow(t, new Vector2(0, 0.3f), 3.5f, new Color(1f, 0.55f, 0.15f), -3, true);
                    break;
                case Kind.Saw:
                    Spin(Art("saw", t, "Art", Vector2.zero, 2.2f, 2.2f, -5, new Color(1f, 0.6f, 0.4f, 0.5f)), -60f);
                    break;
            }
        }

        // py: độ cao của cổng so với gốc của object cổng.
        static void Portal(Transform t, string sprite, Color c, float py)
        {
            c.a = 0.6f;
            Art("beam", t, "Tia", new Vector2(0, 4.5f - t.position.y), 1.8f, 9f, 3, c);
            c.a = 1f;
            Glow(t, new Vector2(0, py), 5f, c, 7, true);
            Art(sprite, t, "Art", new Vector2(0, py), 2.2f, 4f, 8);
        }

        static GameObject BuildPlayer()
        {
            var go = new GameObject("Player");
            Undo.RegisterCreatedObjectUndo(go, "Dựng nhân vật");
            go.transform.position = new Vector3(0, Sim.Half, 0);
            var mark = go.AddComponent<NeonPlayerMark>();
            mark.glow = Art("glow", go.transform, "Glow", Vector2.zero, 2.4f, 2.4f, 9, new Color(0.3f, 0.9f, 1f, 0.5f));
            mark.art = Art("player_cube", go.transform, "Art", Vector2.zero, 1, 1, 10);

            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.22f;
            trail.startWidth = 0.55f;
            trail.endWidth = 0f;
            trail.sortingOrder = 8;
            trail.startColor = new Color(1f, 0.35f, 0.9f, 0.9f);
            trail.endColor = new Color(0.3f, 0.2f, 1f, 0f);
            return go;
        }

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera");
                cg.tag = "MainCamera";
                cam = cg.AddComponent<Camera>();
                cg.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.transform.position = new Vector3(4.5f, 4f, -10f);
        }
    }
}
