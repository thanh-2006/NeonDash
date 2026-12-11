using UnityEngine;

namespace NeonDash
{
    // Hiệu ứng trang trí chỉ chạy khi bấm Play: xoay, nhấp nháy theo nhạc, sóng nước.
    public class NeonAnim : MonoBehaviour
    {
        public enum AnimType { Spin, Pulse, Wave }
        public AnimType type;
        [Tooltip("Tốc độ xoay (độ/giây), chỉ dùng cho Spin")]
        public float speed = 90f;
    }
}
