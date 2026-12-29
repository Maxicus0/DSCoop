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
        const string Term = "CoopTool/Chat";
        const string ActionId = "c0017001-0000-4000-8000-000000000001", BindingId = "c0017001-0000-4000-8000-000000000002";

        static InputAction chat;
        internal static InputAction Interact { get; private set; }
        static TMP_Text hint;
        static float nextHint;
        static readonly System.Reflection.PropertyInfo[] viewerTexts = Array.FindAll(
            typeof(NSP.PCPlayingKeyViewer).GetProperties(), p => typeof(TMP_Text).IsAssignableFrom(p.PropertyType));

        internal static bool Pressed(Keyboard keyboard) => chat != null
            ? chat.WasPressedThisFrame()
            : keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;

        [HarmonyPatch(typeof(KeyRebindManager), "Initialize")]
        [HarmonyPrefix]
        static void Add(PlayerInputData __0)
        {
            try
            {
                var map = __0.asset.FindActionMap("Movement", false);
                Interact = map.FindAction("Interact", false);
                chat = map.FindAction("Chat", false);
                if (chat != null) return;
                bool on = map.enabled;
                if (on) map.Disable();
                try
                {
                    chat = InputActionSetupExtensions.AddAction(map, "Chat", InputActionType.Button, null, null, null, null, null);
                    chat.m_Id = ActionId;
                    var binding = new InputBinding();
                    binding.path = "<Keyboard>/enter";
                    binding.m_Id = BindingId;
                    InputActionSetupExtensions.AddBinding(chat, binding);
                }
                finally { if (on) map.Enable(); }
            }
            catch (Exception e) { Plugin.Logger.LogError("Could not add the Chat control: " + e); }
        }

        [HarmonyPatch(typeof(KeyRebindManager), "RegisterActions")]
        [HarmonyPostfix]
        static void Row(KeyRebindManager __instance)
        {
            if (chat == null) return;
            try { AddName(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Could not name the Chat control: " + e.Message); }
            __instance.Register("Movement", "Chat", Term, default(RebindCategory), false);
        }

        static void AddName()
        {
            LocalizationManager.UpdateSources();
            var source = LocalizationManager.Sources[0];
            var term = source.AddTerm(Term);
            for (int i = 0; i < source.mLanguages.Count; i++)
                term.SetTranslation(i, Word(source.mLanguages[i].Name), null);
            source.UpdateDictionary(true);
        }

        internal static string Word(string language)
        {
            var words = new Dictionary<string, string>
            {
                ["Russian"] = "Чат", ["Korean"] = "채팅", ["Japanese"] = "チャット", ["Chinese"] = "聊天", ["Thai"] = "แชท"
            };
            foreach (var pair in words)
                if (language != null && language.StartsWith(pair.Key)) return pair.Value;
            return "Chat";
        }

        internal static void Hint(bool connected)
        {
            if (Time.unscaledTime < nextHint) return;
            nextHint = Time.unscaledTime + 0.5f;
            try
            {
                if (!connected || chat == null || InputManager.Instance == null) { if (hint != null) hint.gameObject.SetActive(false); return; }
                foreach (var viewer in Resources.FindObjectsOfTypeAll<NSP.PCPlayingKeyViewer>())
                {
                    if (viewer == null || !viewer.gameObject.activeInHierarchy) continue;
                    var labels = Labels(viewer);
                    if (labels.Count < 2) continue;
                    var top = labels[0];
                    if (hint == null || hint.transform.parent != top.transform.parent)
                    {
                        if (hint != null) UnityEngine.Object.Destroy(hint.gameObject);
                        hint = UnityEngine.Object.Instantiate(top.gameObject, top.transform.parent).GetComponent<TMP_Text>();
                        hint.gameObject.name = "CoopChatHint";
                        foreach (var translator in hint.GetComponents<Localize>()) UnityEngine.Object.Destroy(translator);
                        hint.transform.SetAsFirstSibling();
                        hint.transform.position = top.transform.position * 2 - labels[1].transform.position;
                    }
                    var key = NSP.PCPlayingKeyViewer.BuildActionKeyText(chat, InputManager.Instance.InputType);
                    hint.text = key + " " + Word(LocalizationManager.CurrentLanguage);
                    hint.gameObject.SetActive(!string.IsNullOrEmpty(key) && top.gameObject.activeInHierarchy);
                    return;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Chat hint: " + e.Message);
                nextHint = Time.unscaledTime + 30;
            }
        }

        internal static List<TMP_Text> Labels(NSP.PCPlayingKeyViewer viewer)
        {
            var all = new List<TMP_Text>();
            foreach (var property in viewerTexts)
                if (property.GetValue(viewer) is TMP_Text text && text != null)
                    all.Add(text);
            float middle = 0;
            foreach (var text in all) middle += text.transform.position.x / all.Count;
            all.RemoveAll(text => text.transform.position.x > middle);
            all.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            return all;
        }
    }
}
