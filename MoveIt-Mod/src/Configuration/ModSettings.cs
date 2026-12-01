using BepInEx.Configuration;
using KydlCore.Common;
using MoveIt.Core;

namespace MoveIt.Configuration
{
    /// <summary>
    /// All settings in one place (user rule, every mod):
    ///  * PLAYER CONFIG (BepInEx entries below, bound once from Plugin.Awake): only what a player should change. Clear descriptions, ranges,
    ///    drop-downs (enums). Descriptions never mention older versions, old names or old values.
    ///  * DEV-ONLY values (Tunable fields below): fixed values chosen by the user, NOT in the player's file. The user's KydlTools mod (F7) finds
    ///    every static Tunable here by itself and lets the user change it in game - nothing to register.
    /// When the user settles a value in game, it becomes the new fixed value / default here.
    /// </summary>
    internal static class ModSettings
    {
        // [General]
        public static ConfigEntry<bool> EnableMod;
        // no MenuKey: the mod's menu is a set of tabs in the KY hub (F6, KydlCore), see src/Presentation/Hub/Registration/HubTabs.cs
        // One functionality = one [General] switch "Enable <Category>" (PROJECT_RULES 11), only when the mod has several of them, e.g.:
        //   public static ConfigEntry<bool> ColoursEnable;   // bound in General as "Enable Colours" with the value of the old Colours Enable entry;  on only when On && ColoursEnable.Value
        // [Move Tool] keys while the tool is held (D-026); the mouse buttons and wheel are fixed: left = pick / place, right = cancel, wheel = rotate
        public static ConfigEntry<UnityEngine.KeyCode> NudgeForwardKey, NudgeBackKey, NudgeLeftKey, NudgeRightKey, NudgeUpKey, NudgeDownKey;
        public static ConfigEntry<UnityEngine.KeyCode> UndoKey, ResetKey, LevelGroundKey;
        public static ConfigEntry<bool> LevelGroundByDefault;
        public static ConfigEntry<float> NudgeStep, RotateStepDegrees, MaxReach;
        // [DebugLog]
        public static ConfigEntry<bool> DebugLog;

        /// Is the mod switched on ([General] Enable Mod)? Off = inert: no effects; nothing built is removed.
        public static bool On { get { return EnableMod == null || EnableMod.Value; } }

        /// The gate of one feature (IFeature.IsEnabled): Enable Mod AND its own [General] Enable <Feature> (null = a mod with one feature: Enable Mod only).
        /// Read at call time, never cached, so a config change applies at once.
        public static bool FeatureOn(ConfigEntry<bool> ownEnable) { return On && (ownEnable == null || ownEnable.Value); }

        // --- dev-only fixed values (Tunables): not in the config file, KydlTools changes them for testing -----------------------------------
        public static readonly Tunable<float> ExampleSpeed = new Tunable<float>("Example", "ExampleSpeed", 1f, 0f, 10f,
            "Example dev-only value (0-10, with a range as PROJECT_RULES 11 asks): replace or remove. Read it with ModSettings.ExampleSpeed.Value.");

    /// The value the player had in an entry that moved (still in the file as an orphan before DropRemoved deletes it): the first of the
    /// given (section, key, section, key, ...) pairs that holds a bool; true when there is none.
    private static bool Old(ConfigFile c, params string[] sectionAndKey)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Old(c={RuleLog.Shown(c)})");
        // OrphanedEntries is not a public member of every BepInEx 5 build (ConfigTools.DropRemoved reaches it the same way)
        System.Reflection.PropertyInfo orphans = typeof(ConfigFile).GetProperty("OrphanedEntries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        var dict = orphans != null ? orphans.GetValue(c, null) as System.Collections.IDictionary : null;
        for (int i = 0; dict != null && i + 1 < sectionAndKey.Length; i += 2)
        {
            var def = new ConfigDefinition(sectionAndKey[i], sectionAndKey[i + 1]);
            bool b;
            if (dict.Contains(def) && bool.TryParse((dict[def] as string ?? "").Trim(), out b))
            {
                { var returnedAt55 = b; if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Old: returns {RuleLog.Shown(returnedAt55)} (line 55)"); return returnedAt55; }
            }
        }

        { if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Old: no orphaned entry holds a bool for the {sectionAndKey.Length / 2} given section/key pairs (orphans {(dict != null ? dict.Count : 0)}) - returns the default true"); return true; }
    }

        private static ConfigEntry<UnityEngine.KeyCode> Key(ConfigFile c, string name, UnityEngine.KeyCode def, string what)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Key(c={c}, name={name}, def={def}, what={what})");
            { var returnedAt65 = c.Bind("Move Tool", name, def, what + " Only works while the Move Tool is in your hand."); if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Key: returns {returnedAt65} (line 65)"); return returnedAt65; }
        }

        private static ConfigEntry<float> Range(ConfigFile c, string name, float def, float min, float max, string what)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Range(c={c}, name={name}, def={def}, min={min}, max={max}, what={what})");
            { var returnedAt71 = c.Bind("Move Tool", name, def, new ConfigDescription(what, new AcceptableValueRange<float>(min, max))); if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.Range: returns {returnedAt71} (line 71)"); return returnedAt71; }
        }

        private static void BindMoveTool(ConfigFile c)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"ModSettings.BindMoveTool(c={c})");
            NudgeForwardKey = Key(c, "Nudge Forward", UnityEngine.KeyCode.UpArrow, "Moves the held object away from you.");
            NudgeBackKey = Key(c, "Nudge Back", UnityEngine.KeyCode.DownArrow, "Moves the held object towards you.");
            NudgeLeftKey = Key(c, "Nudge Left", UnityEngine.KeyCode.LeftArrow, "Moves the held object to the left.");
            NudgeRightKey = Key(c, "Nudge Right", UnityEngine.KeyCode.RightArrow, "Moves the held object to the right.");
            NudgeUpKey = Key(c, "Raise", UnityEngine.KeyCode.PageUp, "Raises the held object.");
            NudgeDownKey = Key(c, "Lower", UnityEngine.KeyCode.PageDown, "Lowers the held object.");
            UndoKey = Key(c, "Undo", UnityEngine.KeyCode.Z, "Undoes the last move of the selected object.");
            ResetKey = Key(c, "Reset To Original", UnityEngine.KeyCode.R, "Puts the selected object back at its original spot.");
            LevelGroundKey = Key(c, "Level Ground", UnityEngine.KeyCode.G, "Switches levelling the ground at the new spot on or off for this move.");
            LevelGroundByDefault = c.Bind("Move Tool", "Level Ground By Default", true,
                "When on, the ground at the new spot is levelled unless you switch it off with the Level Ground key during the move.");
            NudgeStep = Range(c, "Nudge Step", 0.25f, MoveIt.Features.Moves.Domain.NudgeRules.MinStep, MoveIt.Features.Moves.Domain.NudgeRules.MaxStep, "How far one key press moves the held object, in metres.");
            RotateStepDegrees = Range(c, "Rotate Step", 15f, 1f, 90f, "How many degrees one mouse wheel notch turns the held object.");
            MaxReach = Range(c, "Maximum Reach", 20f, 2f, 100f, "How far from you the new spot may be, in metres.");
        }

        /// Expected outcome: every player entry is bound (returns that check).
        public static bool Bind(ConfigFile c)
        {
            var savedLines = ConfigTools.Capture(c);     // before the first Bind: every Bind saves the file with what BepInEx parsed

            EnableMod = c.Bind("General", "Enable Mod", Old(c, "General", "Enable mod", "General", "EnableAll"),
                ConfigOrder.First("Switches the whole mod on / off while playing. Off: no effects from this mod; things already built stay in the world."));
            BindMoveTool(c);
            DebugLog = c.Bind("DebugLog", "Enable", false,
                "Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off while playing normally.");

            ConfigTools.ApplyCommaFix(c, savedLines);    // after every Bind: "3,5" typed by hand means 3.5, not 35
            ConfigTools.DropRemoved(c);

            EnableMod.SettingChanged += (s, e) => ModLog.Info("Config: Enable Mod = " + EnableMod.Value + (EnableMod.Value ? ", the mod is on" : ", the mod is inert (no effects)"));
            ModLog.Verbose("Config: bound (Enable Mod " + EnableMod.Value + ", debug log " + DebugLog.Value + ")");
            return EnableMod != null && DebugLog != null;
        }
    }
}
