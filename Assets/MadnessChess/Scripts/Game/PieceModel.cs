using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Marks the root of a chess piece model you can edit: the piece prefabs in
    /// Assets/MadnessChess/Prefabs/Pieces and the 32 pieces under Board > Pieces in the scene.
    /// What you see is what the game uses: its pivot sits on the board, it faces +Z (blue arrow),
    /// and the camera sits at the Eye when you possess it (F). Move the Eye to change that view.
    /// </summary>
    [DisallowMultipleComponent]
    public class PieceModel : MonoBehaviour
    {
        public PieceType Type = PieceType.Pawn;
        public PieceColor Side = PieceColor.White;

        [Tooltip("Where the camera sits when you possess this piece (F). Drag it to change the view.")]
        public Transform Eye;

        private void OnDrawGizmosSelected()
        {
            if (Eye == null) return;
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 1f);
            Gizmos.DrawWireSphere(Eye.position, 0.12f);
            Gizmos.DrawRay(Eye.position, Eye.forward * 0.6f);
        }
    }

    public static class UnityUtil
    {
        /// <summary>Destroy that works in Play mode and in the editor (edit mode needs DestroyImmediate).</summary>
        public static void SafeDestroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
