using System;
using System.Collections.Generic;

namespace NeonDash
{
    // Vật lý và dữ liệu màn chơi. Không phụ thuộc UnityEngine.
    public enum Kind { Block, Spike, SpikeDown, Orb, OrbPink, Pad, PortalShip, PortalCube, PortalFlip, PortalNormal, PortalFast, PortalSlow, Chain, Torch, Saw }

    public struct Item
    {
        public Kind kind; public float x, y, w, h;
        public Item(Kind k, float x, float y, float w = 1, float h = 1) { kind = k; this.x = x; this.y = y; this.w = w; this.h = h; }
    }

    public class Level
    {
        public string name;
        public bool fire;
        public float length;
        public readonly List<Item> items = new List<Item>();

        void Add(Kind k, float x, float y, float w = 1, float h = 1) { items.Add(new Item(k, x, y, w, h)); }
        void Block(float x, float y, float w, float h) { Add(Kind.Block, x, y, w, h); }
        void Spikes(float x, int n, float y = 0) { for (int i = 0; i < n; i++) Add(Kind.Spike, x + i, y); }
        void Roof(float x, int n, float y) { for (int i = 0; i < n; i++) Add(Kind.SpikeDown, x + i, y); }
        void Pillar(float x, float gapY, float gap)
        {
            Block(x, 0, 2, gapY);
            Block(x, gapY + gap, 2, 9 - gapY - gap);
        }

        public static Level Make(int index)
        {
            return index == 0 ? Night() : Lava();
        }

        static Level Night()
        {
            var l = new Level { name = "Đêm Tím", fire = false, length = 262 };
            // khởi động
            l.Spikes(16, 1); l.Spikes(26, 1); l.Spikes(36, 2);
            // bậc thang
            l.Block(46, 0, 4, 1); l.Block(53, 0, 4, 2); l.Spikes(57, 2); l.Block(59, 0, 4, 1);
            l.Spikes(71, 2);
            // bệ nhún
            l.Add(Kind.Pad, 80, 0); l.Spikes(82, 2);
            l.Spikes(94, 1);
            // orb
            l.Spikes(104, 5); l.Add(Kind.Orb, 105.5f, 2.3f);
            l.Spikes(118, 2);
            // phi thuyền
            l.Add(Kind.PortalShip, 128, 0);
            l.Pillar(142, 2, 4.5f); l.Pillar(156, 3.5f, 4.5f); l.Pillar(170, 1.5f, 4.5f); l.Pillar(184, 3, 4.5f);
            l.Add(Kind.PortalCube, 196, 0);
            // về đích
            l.Spikes(210, 2); l.Block(219, 0, 5, 1); l.Spikes(224, 3); 
            l.Add(Kind.Orb, 225.5f, 3.0f);
            l.Spikes(238, 1); l.Spikes(248, 2);
            for (int x = 8; x < 262; x += 17) l.Add(Kind.Chain, x, 5.5f + x % 3, 1, 5);
            for (int x = 48; x < 262; x += 43) l.Add(Kind.Torch, x, 6.3f);
            return l;
        }

        static Level Lava()
        {
            var l = new Level { name = "Lò Lửa", fire = true, length = 300 };
            l.Spikes(15, 2); l.Spikes(25, 2); l.Spikes(35, 2);
            l.Block(44, 0, 3, 1); l.Spikes(47, 3); l.Block(50, 0, 3, 1);
            l.Add(Kind.Pad, 60, 0); l.Block(64, 0, 5, 3); l.Spikes(69, 2);
            // chuỗi orb
            l.Spikes(80, 9); l.Add(Kind.Orb, 81.5f, 2.2f); l.Add(Kind.Orb, 85.5f, 2.8f);
            l.Spikes(98, 2);
            // đảo trọng lực
            l.Add(Kind.PortalFlip, 108, 0);
            l.Roof(122, 2, 8); l.Roof(134, 2, 8); l.Block(144, 8, 4, 1); l.Roof(158, 2, 8);
            l.Add(Kind.PortalNormal, 168, 0);
            l.Spikes(184, 2);
            // phi thuyền
            l.Add(Kind.PortalShip, 194, 0);
            l.Pillar(207, 3, 4); l.Pillar(220, 1.5f, 4); l.Pillar(233, 4, 4); l.Pillar(246, 2, 4);
            l.Add(Kind.PortalCube, 256, 0);
            l.Add(Kind.PortalFast, 266, 0);
            l.Spikes(276, 2); l.Spikes(288, 2);
            for (int x = 20; x < 300; x += 23) l.Add(Kind.Saw, x, 7.2f + x % 2);
            for (int x = 10; x < 300; x += 37) l.Add(Kind.Torch, x, 5.4f);
            for (int x = 30; x < 300; x += 29) l.Add(Kind.Chain, x, 6, 1, 5);
            return l;
        }
    }

    public class Sim
    {
        public const float Step = 1f / 120f, Half = 0.45f, Ceiling = 9f;
        // Chỉnh được trong Inspector của object Player (component Neon Player Mark).
        public static float Gravity = 90f, JumpV = 19.5f, PadV = 26f, Fly = 42f, FlyMax = 8f, FallMax = 22f, BaseSpeed = 9f, FastSpeed = 11f;

        public float x, y = Half, vy, speed = BaseSpeed, buffer;
        public int g = 1;
        public bool ship, grounded = true, dead, won;
        public ulong used;
        public int ticks;
        public float Time { get { return ticks * Step; } }
        readonly Level level;
        public Sim(Level l) { level = l; }
        public Sim Clone() { return (Sim)MemberwiseClone(); }

        public void Tick(bool held, bool pressed)
        {
            if (dead || won) return;
            ticks++;
            buffer = pressed ? 0.12f : Math.Max(0, buffer - Step);

            if (!ship && grounded && held) { vy = JumpV * g; buffer = 0; grounded = false; }

            if (ship) vy = Math.Max(-FlyMax, Math.Min(FlyMax, vy + (held ? Fly : -Fly) * g * Step));
            else vy = Math.Max(-FallMax, Math.Min(PadV, vy - Gravity * g * Step));

            float prevY = y;
            x += speed * Step;
            y += vy * Step;
            grounded = false;

            // sàn và trần
            if (y < Half) { y = Half; if (g == 1) { grounded = true; vy = 0; } else if (ship) vy = 0; }
            if (y > Ceiling - Half) { y = Ceiling - Half; if (g == -1) { grounded = true; vy = 0; } else if (ship) vy = 0; }

            int orbIndex = 0;
            foreach (var it in level.items)
            {
                bool isOrb = it.kind == Kind.Orb || it.kind == Kind.OrbPink;
                int orb = isOrb ? orbIndex++ : -1;
                if (it.x > x + 2 || it.x + it.w < x - 2) continue;
                switch (it.kind)
                {
                    case Kind.Block: Collide(it, prevY); break;
                    case Kind.Spike: if (Hit(it.x + 0.33f, it.y, 0.34f, 0.5f)) dead = true; break;
                    case Kind.SpikeDown: if (Hit(it.x + 0.33f, it.y + 0.5f, 0.34f, 0.5f)) dead = true; break;
                    case Kind.Pad:
                        if (Hit(it.x + 0.1f, it.y, 0.8f, 0.25f)) { vy = PadV * g; grounded = false; }
                        break;
                    case Kind.Orb:
                    case Kind.OrbPink:
                        float dx = x - it.x, dy = y - it.y;
                        if (!ship && buffer > 0 && (used & (1UL << orb)) == 0 && dx * dx + dy * dy < 1.5f * 1.5f)
                        {
                            vy = JumpV * g * (it.kind == Kind.Orb ? 1f : 0.75f);
                            used |= 1UL << orb; buffer = 0; grounded = false;
                        }
                        break;
                    case Kind.PortalShip: if (Cross(it.x) && !ship) { ship = true; vy *= 0.4f; } break;
                    case Kind.PortalCube: if (Cross(it.x)) ship = false; break;
                    case Kind.PortalFlip: if (Cross(it.x) && g == 1) { g = -1; grounded = false; } break;
                    case Kind.PortalNormal: if (Cross(it.x) && g == -1) { g = 1; grounded = false; } break;
                    case Kind.PortalFast: if (Cross(it.x)) speed = FastSpeed; break;
                    case Kind.PortalSlow: if (Cross(it.x)) speed = BaseSpeed; break;
                }
                if (dead) return;
            }
            if (x >= level.length) won = true;
        }

        // Chỗ an toàn để lưu điểm hồi sinh: đang đứng yên trên mặt phẳng, phía trước trống 7 ô.
        public bool SafeSpot()
        {
            if (!grounded || ship || dead) return false;
            foreach (var it in level.items)
            {
                if (it.kind == Kind.Chain || it.kind == Kind.Torch || it.kind == Kind.Saw) continue;
                if (it.x < x + 7f && it.x + it.w > x - 1.5f) return false;
            }
            return true;
        }

        bool Cross(float px) { return x >= px && x - speed * Step < px; }

        bool Hit(float left, float bottom, float w, float h)
        {
            return x + Half > left && x - Half < left + w && y + Half > bottom && y - Half < bottom + h;
        }

        void Collide(Item b, float prevY)
        {
            if (!Hit(b.x, b.y, b.w, b.h)) return;
            float top = b.y + b.h, bottom = b.y;
            bool fromAbove = prevY - Half >= top - 0.3f && vy <= 0;
            bool fromBelow = prevY + Half <= bottom + 0.3f && vy >= 0;
            if (fromAbove && (g == 1 || ship)) { y = top + Half; vy = 0; grounded = g == 1; }
            else if (fromBelow && (g == -1 || ship)) { y = bottom - Half; vy = 0; grounded = g == -1; }
            else dead = true;
        }
    }
}
