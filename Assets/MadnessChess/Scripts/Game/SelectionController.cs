using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Picks pieces and squares with the crosshair (or the mouse in Overview).
    /// Left click: select / move. Right click: cancel. F: possess the piece you look at. Tab: overview.
    /// </summary>
    public class SelectionController : MonoBehaviour
    {
        public float MaxDistance = 80f;
        public LayerMask RaycastMask = ~0;

        [Header("References (auto-filled by GameBootstrap)")]
        public GameController Controller;
        public FirstPersonRig Rig;
        public BoardView View;

        public int HoverSquare { get; private set; } = -1;
        public PieceView HoverPiece { get; private set; }
        public int SelectedSquare { get; private set; } = -1;

        private void Update()
        {
            if (Controller == null || Controller.Game == null || Rig == null || View == null) return;
            UpdateHover();
            View.HoverLiftsPiece = Controller.AcceptingInput && HoverPiece != null && HoverPiece.Side == Controller.Game.SideToMove;
            if (Controller.IsPaused || !Rig.InputEnabled || Rig.InCinematic) return;

            if (InputBridge.Pressed(GameKey.Possess))
            {
                if (HoverPiece != null && HoverPiece != Rig.Possessed) Rig.Possess(HoverPiece);
                else if (Rig.Possessed != null) Rig.Unpossess();
            }
            if (InputBridge.Pressed(GameKey.Overview)) Rig.ToggleOverview();

            if (InputBridge.PrimaryClick())
            {
                // First click after unlocking just grabs the mouse again
                // (not while a menu is up: the click belongs to the menu's buttons).
                bool menu = Controller.Current == GameController.State.Promotion || Controller.Current == GameController.State.GameOver;
                if (!Rig.CursorLocked && Rig.CurrentMode != FirstPersonRig.Mode.Overview)
                {
                    if (menu) return;
                    Rig.SetCursorLocked(true);
                    return;
                }
                if (Controller.AcceptingInput) HandleClick();
            }
            if (InputBridge.SecondaryClick())
            {
                Deselect();
                Controller.CancelPromotion();
            }
            if (!Controller.AcceptingInput && SelectedSquare >= 0 && Controller.Current != GameController.State.Promotion)
                Deselect();
        }

        private void UpdateHover()
        {
            int square = -1;
            PieceView piece = null;
            bool overview = Rig.CurrentMode == FirstPersonRig.Mode.Overview;
            if (Rig.Cam != null && (Rig.CursorLocked || overview))
            {
                Ray ray = overview
                    ? Rig.Cam.ScreenPointToRay(InputBridge.PointerPosition())
                    : Rig.Cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, MaxDistance, RaycastMask, QueryTriggerInteraction.Ignore))
                {
                    piece = hit.collider.GetComponentInParent<PieceView>();
                    if (piece != null) square = piece.Square;
                    else
                    {
                        var tag = hit.collider.GetComponent<SquareTag>();
                        if (tag != null) square = tag.Square;
                    }
                }
            }
            HoverSquare = square;
            HoverPiece = piece;
            View.SetHover(square);
        }

        private void HandleClick()
        {
            if (HoverSquare < 0) { Deselect(); return; }
            ChessGame game = Controller.Game;

            if (SelectedSquare >= 0 && game.IsLegalTarget(SelectedSquare, HoverSquare))
            {
                int from = SelectedSquare;
                Deselect();
                Controller.TrySubmitHumanMove(from, HoverSquare);
                return;
            }

            Piece p = game.Board[HoverSquare];
            if (p.Is(game.SideToMove) && HoverSquare != SelectedSquare) Select(HoverSquare);
            else Deselect();
        }

        private void Select(int square)
        {
            SelectedSquare = square;
            View.SetSelection(square, Controller.Game.MovesFrom(square));
            if (Controller.Sfx != null) Controller.Sfx.PlaySelect();
        }

        public void Deselect()
        {
            SelectedSquare = -1;
            if (View != null) View.ClearSelection();
        }
    }
}
