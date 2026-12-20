using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MadnessChess
{
    /// <summary>
    /// Hover animation and sounds for a UI button: the label brightens and slides right, a small red cut mark
    /// draws in on the left and a soft band fades in behind. Every part is optional; tweak the numbers per button.
    /// </summary>
    public class UIButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public float HoverScale = 1f;
        public float Speed = 14f;
        public bool Sounds = true;

        [Header("Text button parts (optional)")]
        public TMP_Text Label;
        public Color LabelNormal = new Color(0.86f, 0.83f, 0.82f, 0.78f);
        public Color LabelHover = Color.white;
        [Tooltip("How far the label slides right on hover (pixels).")]
        public float Slide = 10f;
        [Tooltip("Cut mark drawn in on hover (scales in from the left).")]
        public RectTransform Marker;
        [Tooltip("Soft band behind the label, faded in on hover.")]
        public Graphic Band;
        [Range(0f, 1f)] public float BandAlpha = 0.55f;
        [Tooltip("Keep the hover look on (used for the active tab).")]
        public bool Selected;

        private float target, shown;
        private Vector2 labelHome;
        private bool homeSet;
        private Selectable selectable;

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
            CacheHome();
            Apply(0f);
        }

        private void CacheHome()
        {
            if (homeSet || Label == null) return;
            labelHome = Label.rectTransform.anchoredPosition;
            homeSet = true;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (selectable != null && !selectable.IsInteractable()) return;
            target = 1f;
            if (Sounds && SfxSynth.Instance != null) SfxSynth.Instance.PlayUIHover();
        }

        public void OnPointerExit(PointerEventData e) { target = 0f; }

        public void OnPointerClick(PointerEventData e)
        {
            if (Sounds && SfxSynth.Instance != null) SfxSynth.Instance.PlayUIClick();
        }

        private void OnDisable()
        {
            target = shown = 0f;
            Apply(0f);
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime);
            float goal = Selected ? 1f : target;
            shown = Mathf.Lerp(shown, goal, k);
            if (Mathf.Abs(shown - goal) < 0.001f) shown = goal;
            Apply(shown);
        }

        private void Apply(float h)
        {
            float e = h * h * (3f - 2f * h);
            float s = Mathf.Lerp(1f, HoverScale, e);
            transform.localScale = new Vector3(s, s, 1f);
            if (Label != null)
            {
                CacheHome();
                Label.color = Color.Lerp(LabelNormal, LabelHover, e);
                Label.rectTransform.anchoredPosition = labelHome + new Vector2(Slide * e, 0f);
            }
            if (Marker != null) Marker.localScale = new Vector3(e, 1f, 1f);
            if (Band != null)
            {
                Color c = Band.color;
                c.a = BandAlpha * e;
                Band.color = c;
            }
        }
    }
}
