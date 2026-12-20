using TMPro;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Makes each letter of a TextMeshPro text shake on its own, with the odd bigger twitch.
    /// Used on the whispers and the menu title. Works on any TMP text: add the component and tune.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TextJitter : MonoBehaviour
    {
        [Tooltip("Normal shake per letter, in canvas pixels.")]
        public float Amount = 1.2f;
        [Tooltip("How often the letters jump to a new position.")]
        public float StepsPerSecond = 14f;
        [Tooltip("Chance per letter, per step, of a bigger twitch.")]
        [Range(0f, 1f)] public float TwitchChance = 0.02f;
        public float TwitchAmount = 7f;

        private TMP_Text text;
        private uint id;

        private void Awake()
        {
            text = GetComponent<TMP_Text>();
            id = (uint)Random.Range(1, int.MaxValue);
        }

        private static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16;
            return x;
        }

        private void LateUpdate()
        {
            if (text == null || (Amount <= 0f && TwitchChance <= 0f)) return;
            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            uint step = (uint)Mathf.FloorToInt(Time.unscaledTime * Mathf.Max(1f, StepsPerSecond));
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) continue;
                uint h = Hash(step * 7919u + (uint)i * 104729u + id);
                float rx = (h & 0xFFFF) / 65535f * 2f - 1f;
                float ry = ((h >> 16) & 0xFFFF) / 65535f * 2f - 1f;
                float amp = (Hash(h) & 0xFFFF) / 65535f < TwitchChance ? TwitchAmount : Amount;
                Vector3 off = new Vector3(rx, ry, 0f) * amp;
                Vector3[] verts = info.meshInfo[c.materialReferenceIndex].vertices;
                int v = c.vertexIndex;
                verts[v] += off; verts[v + 1] += off; verts[v + 2] += off; verts[v + 3] += off;
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
