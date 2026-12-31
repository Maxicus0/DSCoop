using System;
using System.Collections.Generic;
using HarmonyLib;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoopTool
{
    static class Controls
    {
        const string Map = "Movement";

        // A key of the mod's, listed and rebound with the game's own keyboard controls.
        sealed class Control
        {
            internal readonly string Name, Term, Path, ActionId, BindingId;
            internal readonly Phrase Word;
            internal InputAction Action;
            internal TMP_Text Hint;

            internal Control(string name, Phrase word, string path, string actionId, string bindingId)
            {
                Name = name;
                Term = "CoopTool/" + name;
                Word = word;
                Path = path;
                ActionId = actionId;
                BindingId = bindingId;
            }
        }

        static readonly Control chat = new("Chat", Phrase.Chat, "<Keyboard>/enter",
            "c0017001-0000-4000-8000-000000000001", "c0017001-0000-4000-8000-000000000002");
        static readonly Control duel = new("Duel", Phrase.Duel, "<Keyboard>/f4",
            "c0017001-0000-4000-8000-000000000003", "c0017001-0000-4000-8000-000000000004");
        static readonly Control[] all = { chat, duel };

        internal static InputAction Interact { get; private set; }
        static float nextHint;
        static readonly System.Reflection.PropertyInfo[] viewerTexts = Array.FindAll(
            typeof(NSP.PCPlayingKeyViewer).GetProperties(), p => typeof(TMP_Text).IsAssignableFrom(p.PropertyType));

        internal static bool ChatPressed(Keyboard keyboard) => chat.Action != null
            ? chat.Action.WasPressedThisFrame()
            : keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;

        internal static bool DuelPressed(Keyboard keyboard) => duel.Action != null
            ? duel.Action.WasPressedThisFrame()
            : keyboard.f4Key.wasPressedThisFrame;

        // The duel key as the game draws keys: a picture tag for TextMeshPro, empty when nothing is bound.
        internal static string DuelKey() => duel.Action != null && InputManager.Instance != null
            ? NSP.PCPlayingKeyViewer.BuildActionKeyText(duel.Action, InputManager.Instance.InputType) : "";

        [HarmonyPatch(typeof(KeyRebindManager), "Initialize")]
        [HarmonyPrefix]
        static void Add(PlayerInputData __0)
        {
            try
            {
                var map = __0.asset.FindActionMap(Map, false);
                Interact = map.FindAction("Interact", false);
                foreach (var control in all) Add(map, control);
            }
            catch (Exception e) { Plugin.Logger.LogError("Could not add the mod's controls: " + e); }
        }

        static void Add(InputActionMap map, Control control)
        {
            control.Action = map.FindAction(control.Name, false);
            if (control.Action != null) return;
            bool on = map.enabled;
            if (on) map.Disable();
            try
            {
                var action = InputActionSetupExtensions.AddAction(map, control.Name, InputActionType.Button, null, null, null, null, null);
                action.m_Id = control.ActionId;
                var binding = new InputBinding();
                binding.path = control.Path;
                binding.m_Id = control.BindingId;
                InputActionSetupExtensions.AddBinding(action, binding);
                control.Action = action;
            }
            finally { if (on) map.Enable(); }
        }

        [HarmonyPatch(typeof(KeyRebindManager), "RegisterActions")]
        [HarmonyPostfix]
        static void Rows(KeyRebindManager __instance)
        {
            foreach (var control in all)
            {
                if (control.Action == null) continue;
                try { AddName(control); }
                catch (Exception e) { Plugin.Logger.LogWarning($"Could not name the {control.Name} control: " + e.Message); }
                __instance.Register(Map, control.Name, control.Term, default(RebindCategory), false);
            }
        }

        static void AddName(Control control)
        {
            LocalizationManager.UpdateSources();
            var source = LocalizationManager.Sources[0];
            var term = source.AddTerm(control.Term);
            for (int i = 0; i < source.mLanguages.Count; i++)
                term.SetTranslation(i, Loc.T(control.Word), null);
            source.UpdateDictionary(true);
        }

        internal static void Relabel()
        {
            nextHint = 0;
            foreach (var control in all)
            {
                if (control.Action == null) continue;
                try
                {
                    AddName(control);
                    foreach (var item in Resources.FindObjectsOfTypeAll<Localize>())
                        if (item != null && item.enabled && item.Term == control.Term) item.OnLocalize(true);
                }
                catch (Exception e) { Plugin.Logger.LogWarning($"Renaming the {control.Name} control: " + e.Message); }
            }
        }

        // Chat is added above the game's hints on the left, the duel key above those on the right (the attack's side).
        internal static void Hints(bool connected)
        {
            if (Time.unscaledTime < nextHint) return;
            nextHint = Time.unscaledTime + 0.5f;
            try
            {
                Hint(chat, connected, false, chat.Word);
                Hint(duel, connected && Duel.Here, true, Duel.Idle ? duel.Word : Phrase.Cancel);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Key hints: " + e.Message);
                nextHint = Time.unscaledTime + 30;
            }
        }

        static void Hint(Control control, bool wanted, bool right, Phrase phrase)
        {
            var hint = control.Hint;
            if (!wanted || control.Action == null || InputManager.Instance == null)
            {
                if (hint != null) hint.gameObject.SetActive(false);
                return;
            }
            foreach (var viewer in Resources.FindObjectsOfTypeAll<NSP.PCPlayingKeyViewer>())
            {
                if (viewer == null || !viewer.gameObject.activeInHierarchy) continue;
                var labels = Labels(viewer, right);
                if (labels.Count < 2) continue;
                var top = labels[0];
                if (hint == null || hint.transform.parent != top.transform.parent)
                {
                    if (hint != null) UnityEngine.Object.Destroy(hint.gameObject);
                    hint = control.Hint = UnityEngine.Object.Instantiate(top.gameObject, top.transform.parent).GetComponent<TMP_Text>();
                    hint.gameObject.name = "Coop" + control.Name + "Hint";
                    foreach (var translator in hint.GetComponents<Localize>()) UnityEngine.Object.Destroy(translator);
                    hint.transform.SetAsFirstSibling();
                    hint.transform.position = top.transform.position * 2 - labels[1].transform.position;
                }
                var key = NSP.PCPlayingKeyViewer.BuildActionKeyText(control.Action, InputManager.Instance.InputType);
                var word = Loc.T(phrase);
                Window.LoadFontsFor(word);
                // As the game words its own hints: key first on the left, key last on the right.
                hint.text = right ? word + " " + key : key + " " + word;
                hint.gameObject.SetActive(!string.IsNullOrEmpty(key) && top.gameObject.activeInHierarchy);
                return;
            }
        }

        internal static List<TMP_Text> Labels(NSP.PCPlayingKeyViewer viewer, bool right = false)
        {
            var texts = new List<TMP_Text>();
            foreach (var property in viewerTexts)
                if (property.GetValue(viewer) is TMP_Text text && text != null)
                    texts.Add(text);
            float middle = 0;
            foreach (var text in texts) middle += text.transform.position.x / texts.Count;
            texts.RemoveAll(text => text.transform.position.x > middle != right);
            texts.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            return texts;
        }
    }
}
