using KydlCore.Common;
using KydlCore.Core;
using MoveIt.Bootstrap;
using MoveIt.Configuration;
using MoveIt.Core;

namespace MoveIt.Features.Tool.Infrastructure
{
    /// <summary>
    /// The Tool feature (Architecture.md): the Move Tool item in the game (KyPrefabs clone, recipe, KY-Items). The items stay registered whatever the
    /// Enable switch says (PROJECT_RULES 17); the input and the ghost respect Enable Mod. Gate: Enable Mod.
    /// </summary>
    internal sealed class ToolFeature : IFeature
    {
        internal const string FeatureId = "tool";
        bool _started;

        internal ToolFeature(DependencyRegistry deps)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"ToolFeature.ToolFeature(deps={RuleLog.Shown(deps)})");
        }

        public string Id { get { return FeatureId; } }

        public bool IsEnabled() { return ModSettings.FeatureOn(null); }

        public bool Start()
        {
            bool registered = MoveToolItem.Start();
            _started = registered;
            ModLog.State("tool feature", "stopped", "started", "move tool item registered=" + registered);
            return _started;
        }

        public bool Stop()
        {
            _started = false;
            ModLog.State("tool feature", "started", "stopped", "Enable Mod switched off or the mod unloads");
            return !_started;
        }
    }
}
