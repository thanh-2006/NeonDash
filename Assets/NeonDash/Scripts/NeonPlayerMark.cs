using UnityEngine;

namespace NeonDash
{
    // Đánh dấu object Player nằm trong Scene. Game dùng chính object này làm nhân vật.
    // Các ô bên dưới chỉnh được trực tiếp trong Inspector: nhảy, trọng lực, tốc độ...
    public class NeonPlayerMark : MonoBehaviour
    {
        [Header("Hình (không cần đổi)")]
        public SpriteRenderer art;
        public SpriteRenderer glow;

        [Header("Chỉnh nhân vật")]
        [Tooltip("Lực nhảy. Càng lớn nhảy càng cao")]
        public float jumpForce = 19.5f;
        [Tooltip("Trọng lực. Càng lớn rơi càng nhanh, nhảy càng ngắn")]
        public float gravity = 90f;
        [Tooltip("Tốc độ chạy bình thường")]
        public float runSpeed = 9f;
        [Tooltip("Tốc độ sau khi qua cổng tăng tốc")]
        public float fastSpeed = 11f;
        [Tooltip("Lực đẩy của bệ nhún")]
        public float padForce = 26f;
        [Tooltip("Tốc độ rơi tối đa")]
        public float maxFallSpeed = 22f;

        [Header("Phi thuyền")]
        public float shipLift = 42f;
        public float shipMaxSpeed = 8f;

        public void Apply()
        {
            Sim.JumpV = jumpForce;
            Sim.Gravity = gravity;
            Sim.BaseSpeed = runSpeed;
            Sim.FastSpeed = fastSpeed;
            Sim.PadV = padForce;
            Sim.FallMax = maxFallSpeed;
            Sim.Fly = shipLift;
            Sim.FlyMax = shipMaxSpeed;
        }
    }
}
