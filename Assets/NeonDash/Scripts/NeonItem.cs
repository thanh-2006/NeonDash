using UnityEngine;

namespace NeonDash
{
    // Một vật thể của màn chơi. Vị trí (Transform) chính là vị trí va chạm trong game.
    // Block, Spike, SpikeDown, Pad: vị trí = góc dưới trái của ô.
    // Orb, Cổng, Chain, Torch, Saw: vị trí = tâm.
    public class NeonItem : MonoBehaviour
    {
        public Kind kind;
        [Tooltip("Chiều rộng (chỉ dùng cho Block)")]
        public float w = 1;
        [Tooltip("Chiều cao (chỉ dùng cho Block)")]
        public float h = 1;

#if UNITY_EDITOR
        void OnValidate() { if (kind == Kind.Block) UnityEditor.EditorApplication.delayCall += () => { if (this != null) RefreshBlock(); }; }
#endif

        // Cập nhật hình của khối theo w, h (gạch trên "Top" + gạch dưới "Fill").
        public void RefreshBlock()
        {
            var top = transform.Find("Top");
            var fill = transform.Find("Fill");
            if (top == null || fill == null) return;
            var tr = top.GetComponent<SpriteRenderer>();
            var fr = fill.GetComponent<SpriteRenderer>();
            if (tr == null || fr == null) return;

            w = Mathf.Max(0.1f, w);
            h = Mathf.Max(0.1f, h);
            bool hanging = transform.position.y + h >= Sim.Ceiling - 0.001f;
            float th = Mathf.Min(1f, h);
            float fh = h - th;

            tr.size = new Vector2(w, th);
            tr.flipY = hanging;
            top.localPosition = new Vector3(w / 2f, hanging ? th / 2f : h - th / 2f, 0);

            fr.enabled = fh > 0.01f;
            if (fr.enabled)
            {
                fr.size = new Vector2(w, fh);
                fr.flipY = hanging;
                fill.localPosition = new Vector3(w / 2f, hanging ? th + fh / 2f : fh / 2f, 0);
            }
        }
    }
}
