using UnityEngine;

namespace NeonDash
{
    // Gốc của một màn chơi nằm trong Scene. Mỗi màn là một object, bên trong là khối, gai, orb, cổng...
    // Game đọc vị trí các object NeonItem bên trong để tính va chạm, nên kéo thả trong Scene là đổi được màn chơi.
    public class NeonLevelRoot : MonoBehaviour
    {
        [Tooltip("0 = Đêm Tím, 1 = Lò Lửa (khớp với nút chọn màn ở menu)")]
        public int index;
        public string levelName = "Màn chơi";
        [Tooltip("Màu lửa (đỏ cam) thay vì màu xanh")]
        public bool fire;
        [Tooltip("Dùng khi không có object 'Finish'. Bình thường vị trí x của object 'Finish' là điểm về đích.")]
        public float length = 262;
    }
}
