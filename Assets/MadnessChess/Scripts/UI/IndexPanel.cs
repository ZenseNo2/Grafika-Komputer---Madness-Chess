using System.Collections.Generic;
using MadnessChess.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MadnessChess
{
    /// <summary>
    /// The Index (from the main menu and the pause menu): tabs for Controls, Madness (every event and what it
    /// does) and Items. The Madness and Items rows are filled from the game's own lists when the Index first
    /// opens, so new events and items show up here by themselves. Built by Tools > Madness Chess > Build UI
    /// and Build Main Menu; restyle the row templates (inactive, under each list) in the Hierarchy.
    /// </summary>
    public class IndexPanel : MonoBehaviour
    {
        [Tooltip("Controls, Madness, Items (in this order).")]
        public Button[] Tabs;
        public GameObject[] Pages;
        [Tooltip("Back button. The menu that owns the Index wires it.")]
        public Button CloseButton;
        public RectTransform MadnessList;
        public RectTransform ItemList;
        public GameObject MadnessRowTemplate;
        public GameObject ItemRowTemplate;
        [Tooltip("Icon per item kind, used when an item has no icon of its own.")]
        public Sprite[] ItemIcons;
        [Tooltip("Tab shown the first time the Index opens.")]
        public int StartTab = 0;

        private bool filled, wired;
        private int current = -1;

        /// <summary>Shows the Index on a tab (-1 = the last one used).</summary>
        public void Open(int tab = -1)
        {
            gameObject.SetActive(true);
            Wire();
            Fill();
            Select(tab >= 0 ? tab : (current >= 0 ? current : StartTab));
        }

        private void Wire()
        {
            if (wired || Tabs == null) return;
            wired = true;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int k = i;
                if (Tabs[i] != null) Tabs[i].onClick.AddListener(() => Select(k));
            }
        }

        public void Select(int tab)
        {
            if (Pages == null || Pages.Length == 0) return;
            current = Mathf.Clamp(tab, 0, Pages.Length - 1);
            for (int i = 0; i < Pages.Length; i++) if (Pages[i] != null) Pages[i].SetActive(i == current);
            if (Tabs == null) return;
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (Tabs[i] == null) continue;
                var fx = Tabs[i].GetComponent<UIButtonFX>();
                if (fx != null) fx.Selected = i == current;
            }
        }

        private void Update()
        {
            // Q / E or the arrow keys flip through the tabs.
            if (Pages == null || Pages.Length < 2) return;
            if (InputBridge.Pressed(GameKey.Up) || InputBridge.Pressed(GameKey.Left)) Select((current + Pages.Length - 1) % Pages.Length);
            else if (InputBridge.Pressed(GameKey.Down) || InputBridge.Pressed(GameKey.Right)) Select((current + 1) % Pages.Length);
        }

        // ------------------------------------------------------------------ rows

        private void Fill()
        {
            if (filled) return;
            filled = true;
            FillMadness();
            FillItems();
        }

        private void FillMadness()
        {
            if (MadnessList == null || MadnessRowTemplate == null) return;
            var director = Object.FindAnyObjectByType<MadnessDirector>();
            foreach (MadnessEvent ev in MadnessLibrary.CreateDefault())
            {
                if (director != null && !EventEnabled(director, ev.Id)) continue;
                var row = Instantiate(MadnessRowTemplate, MadnessList);
                row.name = ev.Title;
                row.SetActive(true);
                SetText(row, "Title", ev.Title);
                // Events never strike while Lucid, so the earliest tier is Uneasy.
                int tier = Mathf.Clamp(Mathf.FloorToInt(ev.MinMadness * 5f + 0.0001f), 1, 4);
                SetText(row, "Tier", MadnessDirector.TierNames[tier].ToUpperInvariant());
                SetText(row, "Text", ev.Description);
            }
        }

        private static bool EventEnabled(MadnessDirector d, string id)
        {
            if (d.Events == null) return true;
            foreach (var s in d.Events) if (s != null && s.Id == id) return s.Enabled;
            return true;
        }

        private void FillItems()
        {
            if (ItemList == null || ItemRowTemplate == null) return;
            var items = new List<ItemDefinition>();
            var director = Object.FindAnyObjectByType<ItemDirector>();
            if (director != null && director.Items != null && director.Items.Count > 0)
            {
                foreach (var d in director.Items) if (d != null && d.Enabled) items.Add(d);
            }
            else
            {
                foreach (ItemKind k in System.Enum.GetValues(typeof(ItemKind))) items.Add(ItemDirector.Default(k));
            }
            foreach (var item in items)
            {
                var row = Instantiate(ItemRowTemplate, ItemList);
                row.name = item.Name;
                row.SetActive(true);
                var name = SetText(row, "Name", item.Name);
                if (name != null) name.color = Color.Lerp(item.Tint, Color.white, 0.2f);
                SetText(row, "Text", item.Description);
                var icon = row.transform.Find("Icon");
                var img = icon != null ? icon.GetComponent<Image>() : null;
                if (img != null)
                {
                    Sprite s = item.Icon;
                    if (s == null && ItemIcons != null && (int)item.Kind < ItemIcons.Length) s = ItemIcons[(int)item.Kind];
                    img.sprite = s;
                    img.color = item.Tint;
                    img.enabled = s != null;
                }
            }
        }

        private static TMP_Text SetText(GameObject row, string child, string text)
        {
            var t = row.transform.Find(child);
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp != null) tmp.text = text;
            return tmp;
        }
    }
}
