using UnityEngine;

namespace MadnessChess
{
    /// <summary>Tag on each board tile so raycasts know which square was hit.</summary>
    public class SquareTag : MonoBehaviour
    {
        public int Square;
    }
}
