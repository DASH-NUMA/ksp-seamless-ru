using System;
using UnityEngine;
using KSP.UI.Screens;

namespace Seamless
{
    /// <summary>
    /// The Seamless settings menu: the two-row "SEAM LESS" button on the mod
    /// toolbar opens a KCT-style window with three tabs - transitions, features (arrival
    /// cinematics and the arrival card's planet info) and keybinds. Edits are
    /// kept in a copy until Save writes them to settings.cfg; Cancel, the close
    /// button and a right click discard them.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class SettingsUI : MonoBehaviour
    {
        private const int WindowId = 0x7A31;
        private const string KeyLockId = "SeamlessKeyBind";
        private static ApplicationLauncherButton button;

        private static bool windowOpen;
        private static Settings draft;
        private static int tab;
        private static Rect windowPos;
        private static float layoutScale;
        private static bool uiHidden;
        private static bool drawLogged;
        private static int capture = -1;   // 0 = skip key, 1 = preview key, -1 = not capturing

        private static bool InGameScene
        {
            get { return HighLogic.LoadedScene != GameScenes.MAINMENU && HighLogic.LoadedScene != GameScenes.LOADINGBUFFER; }
        }

        private void Awake()
        {
            windowOpen = false;
            draft = null;
            ReleaseKeyCapture();
            uiHidden = false;
            GameEvents.onGUIApplicationLauncherReady.Add(OnLauncherReady);
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
            if (button != null)
                ReleaseButton();
        }

        private void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(OnLauncherReady);
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);
            if (windowOpen)
                CloseWindow();
            else
                ReleaseKeyCapture();
        }

        private void OnLauncherReady()
        {
            if (InGameScene)
                TryCreateLauncherButton();
        }

        // EventVoid subscriptions must be instance methods: KSP's EventVoid.Add reads the
        // delegate's Target, and a static method's Target is null (NullReferenceException).
        private void OnHideUI() { uiHidden = true; }
        private void OnShowUI() { uiHidden = false; }

        private static void TryCreateLauncherButton()
        {
            if (button != null || ApplicationLauncher.Instance == null || !ApplicationLauncher.Ready)
                return;
            try
            {
                var scenes =
                    ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.FLIGHT |
                    ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.SPH |
                    ApplicationLauncher.AppScenes.TRACKSTATION | ApplicationLauncher.AppScenes.VAB;
                // AddModApplication puts the button on the mod toolbar (the mod list), not
                // the stock primary toolbar. The stock click handler is onLeftClick.
                button = ApplicationLauncher.Instance.AddModApplication(
                    null, null, null, null, null, null, scenes, SeamlessUI.MenuIcon);
                if (button == null) return;
                button.onLeftClick = OnToolbarClick;
            }
            catch (Exception e)
            {
                button = null;
                Log.Warn("settings toolbar button unavailable: " + e.Message);
            }
        }

        private static void OnToolbarClick()
        {
            Log.Info("settings button clicked");
            if (windowOpen) CloseWindow();
            else OpenWindow();
        }

        private static void PressButton()
        {
            if (button == null) return;
            try { button.SetTrue(false); }
            catch (Exception) { }
        }

        private static void ReleaseButton()
        {
            if (button == null) return;
            try { button.SetFalse(false); }
            catch (Exception) { }
        }

        private static void OpenWindow()
        {
            draft = Settings.Load();
            tab = 0;
            ReleaseKeyCapture();
            float scale = SeamlessUI.UIScale;
            if (windowPos.width <= 1f || layoutScale != scale)
            {
                layoutScale = scale;
                float w = SeamlessUI.SF(432f);
                windowPos = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.15f, w, 1f);
            }
            windowOpen = true;
            drawLogged = false;
            Log.Info("settings window opened");
            PressButton();
        }

        private static void CloseWindow()
        {
            windowOpen = false;
            draft = null;
            ReleaseKeyCapture();
            windowPos.height = 1f;
            ReleaseButton();
        }

        private static void SaveAndClose()
        {
            if (draft != null)
            {
                bool ok = draft.Save();
                if (ok) Director.SettingsChanged();
                else Log.Warn("settings were not written to settings.cfg");
            }
            CloseWindow();
        }

        private static void SelectTab(int t)
        {
            if (tab == t) return;
            tab = t;
            ReleaseKeyCapture();
        }

        private void OnGUI()
        {
            if (!windowOpen || draft == null || uiHidden || !InGameScene)
                return;
            HandleCapture(Event.current);
            windowPos = SeamlessUI.Window(WindowId, windowPos, Loc.T("SettingsTitle"), DrawContents, CloseWindow);
            if (!drawLogged)
            {
                drawLogged = true;
                Log.Info("settings window drawn " + windowPos.width.ToString("F0") + " x " + windowPos.height.ToString("F0"));
            }
        }

        /// <summary>Starts listening for a key press for one of the two keybinds. The
        /// game's controls are locked while listening so the press does not also stage,
        /// throttle or pause the craft; the click / Escape cancels it.</summary>
        private static void StartKeyCapture(int slot)
        {
            capture = slot;
            try { InputLockManager.SetControlLock(ControlTypes.All, KeyLockId); }
            catch (Exception) { }
        }

        private static void ReleaseKeyCapture()
        {
            capture = -1;
            try { InputLockManager.RemoveControlLock(KeyLockId); }
            catch (Exception) { }
        }

        private static void HandleCapture(Event e)
        {
            if (capture < 0 || e == null) return;
            if (e.type == EventType.KeyDown)
            {
                KeyCode k = e.keyCode;
                if (k == KeyCode.None) return;
                if (k == KeyCode.Escape) { ReleaseKeyCapture(); e.Use(); return; }
                if (draft == null) { ReleaseKeyCapture(); return; }
                if (capture == 0) draft.skipKey = k;
                else draft.previewKey = k;
                ReleaseKeyCapture();
                e.Use();
            }
            else if (e.type == EventType.MouseDown)
            {
                ReleaseKeyCapture();
            }
        }

        private static void DrawContents()
        {
            float contentW = SeamlessUI.SF(416f);
            GUILayout.BeginVertical(GUILayout.Width(contentW));

            GUILayout.BeginHorizontal();
            if (SeamlessUI.TabButton(tab == 0, Loc.T("TabTransitions"), GUILayout.ExpandWidth(true)) && tab != 0)
                SelectTab(0);
            GUILayout.Space(SeamlessUI.SF(4f));
            if (SeamlessUI.TabButton(tab == 1, Loc.T("TabFeatures"), GUILayout.ExpandWidth(true)) && tab != 1)
                SelectTab(1);
            GUILayout.Space(SeamlessUI.SF(4f));
            if (SeamlessUI.TabButton(tab == 2, Loc.T("TabKeys"), GUILayout.ExpandWidth(true)) && tab != 2)
                SelectTab(2);
            GUILayout.EndHorizontal();

            GUILayout.Space(SeamlessUI.SF(5f));
            // No scroll view: all rows are laid out directly. The pane keeps at least 342
            // design px below the tabs (about a fifth more than the 270 px scrolling pane),
            // so the usual content fits without scrollbars; longer translated text simply
            // grows the window.
            GUILayout.BeginVertical(GUILayout.MinHeight(SeamlessUI.SF(342f)));
            if (tab == 0) DrawTransitions();
            else if (tab == 1) DrawFeatures();
            else DrawKeys();
            GUILayout.EndVertical();

            GUILayout.Space(SeamlessUI.SF(6f));
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (SeamlessUI.Button(Loc.T("Save"), GUILayout.Width(SeamlessUI.SF(92f))))
                SaveAndClose();
            if (SeamlessUI.Button(Loc.T("Cancel"), GUILayout.Width(SeamlessUI.SF(92f))))
                CloseWindow();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private static void DrawTransitions()
        {
            BoolRow(Loc.T("MasterEnable"), ref draft.enabled);
            Hint(Loc.T("MasterHint"));
            SeamlessUI.Section(Loc.T("SectionTransitions"));
            BoolRow(Loc.T("TrSpaceCenter"), ref draft.spaceCenterTransition);
            BoolRow(Loc.T("TrTrackingStation"), ref draft.trackingStationTransition);
            BoolRow(Loc.T("TrVesselSwitch"), ref draft.vesselSwitchTransition);
            BoolRow(Loc.T("TrFlySpaceCenter"), ref draft.flyFromSpaceCenter);
            BoolRow(Loc.T("TrFlyTrackingStation"), ref draft.flyFromTrackingStation);
            BoolRow(Loc.T("TrEditor"), ref draft.editorTransition);
            BoolRow(Loc.T("TrEditorExit"), ref draft.editorExitTransition);
            BoolRow(Loc.T("TrKscToTracking"), ref draft.trackingFromSpaceCenter);
            BoolRow(Loc.T("TrTrackingToKsc"), ref draft.spaceCenterFromTrackingStation);
            BoolRow(Loc.T("TrLaunch"), ref draft.launchTransition);
            BoolRow(Loc.T("TrSaveLoad"), ref draft.saveLoadTransition);
            BoolRow(Loc.T("TrMainMenu"), ref draft.mainMenuTransition);
        }

        private static void DrawFeatures()
        {
            SeamlessUI.Section(Loc.T("SectionCinematics"));
            BoolRow(Loc.T("Cinematics"), ref draft.cinematics);
            Hint(Loc.T("CinematicsHint"));
            BoolRow("    " + Loc.T("IncludeStars"), ref draft.includeStars);

            GUILayout.Space(SeamlessUI.SF(6f));
            SeamlessUI.Section(Loc.T("SectionPlanetInfo"));
            BoolRow(Loc.T("PlanetFacts"), ref draft.showPlanetFacts);
            Hint(Loc.T("PlanetFactsHint"));
            BoolRow("    " + Loc.T("PlanetSize"), ref draft.showPlanetSize);
            BoolRow("    " + Loc.T("PlanetAtmosphere"), ref draft.showPlanetAtmosphere);
            BoolRow("    " + Loc.T("PlanetDayMoons"), ref draft.showPlanetDayMoons);

            GUILayout.Space(SeamlessUI.SF(6f));
            SeamlessUI.Section(Loc.T("SectionCardDetails"));
            BoolRow(Loc.T("ShowApPe"), ref draft.showApPe);
            BoolRow(Loc.T("ShowMissionTime"), ref draft.showMissionTime);
            BoolRow(Loc.T("ShowVesselMarker"), ref draft.showVesselMarker);
            Hint(Loc.T("VesselMarkerHint"));
        }

        private static void DrawKeys()
        {
            SeamlessUI.Section(Loc.T("SectionKeys"));
            KeyRow(0, Loc.T("SkipKeyLabel"), Loc.T("SkipKeyHint"));
            GUILayout.Space(SeamlessUI.SF(8f));
            KeyRow(1, Loc.T("PreviewKeyLabel"), Loc.T("PreviewKeyHint"));
        }

        private static void BoolRow(string label, ref bool value)
        {
            GUILayout.BeginHorizontal(SeamlessUI.RowContainer);
            GUILayout.Label(label, SeamlessUI.RowLabel, GUILayout.ExpandWidth(true));
            if (SeamlessUI.ToggleButton(value, value ? Loc.T("On") : Loc.T("Off"), GUILayout.Width(SeamlessUI.SF(52f))))
                value = !value;
            GUILayout.EndHorizontal();
        }

        private static void Hint(string text)
        {
            GUILayout.Label(text, SeamlessUI.HintLabel, GUILayout.ExpandWidth(true));
        }

        private static void KeyRow(int slot, string label, string hint)
        {
            GUILayout.BeginHorizontal(SeamlessUI.RowContainer);
            GUILayout.Label(label, SeamlessUI.RowLabel, GUILayout.ExpandWidth(true));
            KeyCode current = slot == 0 ? draft.skipKey : draft.previewKey;
            string shown = capture == slot ? Loc.T("PressKey") : KeyLabel(current);
            if (SeamlessUI.ToggleButton(capture == slot, shown, GUILayout.Width(SeamlessUI.SF(150f))))
                StartKeyCapture(slot);
            if (SeamlessUI.Button(Loc.T("ClearKey"), GUILayout.Width(SeamlessUI.SF(56f))))
            {
                if (slot == 0) draft.skipKey = KeyCode.None;
                else draft.previewKey = KeyCode.None;
                ReleaseKeyCapture();
            }
            GUILayout.EndHorizontal();
            Hint(hint);
        }

        private static string KeyLabel(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.None: return Loc.T("NoneKey");
                case KeyCode.KeypadMultiply: return "Keypad *";
                case KeyCode.KeypadDivide: return "Keypad /";
                case KeyCode.KeypadPlus: return "Keypad +";
                case KeyCode.KeypadMinus: return "Keypad -";
                case KeyCode.KeypadEnter: return "Keypad Enter";
                case KeyCode.KeypadPeriod: return "Keypad .";
                case KeyCode.Return: return "Enter";
            }
            string n = k.ToString();
            if (n.StartsWith("Keypad", StringComparison.Ordinal)) return "Keypad " + n.Substring(6);
            if (n.StartsWith("Alpha", StringComparison.Ordinal)) return "Alpha " + n.Substring(5);
            return n;
        }
    }
}
