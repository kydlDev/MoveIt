using KydlCore.Common;
using KydlCore.Core;
using MoveIt.Bootstrap;
using MoveIt.Configuration;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The Moves feature (Architecture.md, D-023): the server-authoritative move of a selected object, with undo / reset per object (D-024).
    /// T-006 step (a) only brings the pure rules (Features/Moves/Domain); this adapter is the place where step (b) registers the move request RPC,
    /// the server pipeline and the "Moved" broadcast. Gate: Enable Mod.
    /// </summary>
    internal sealed class MovesFeature : IFeature
    {
        internal const string FeatureId = "moves";
        bool _started;

        internal MovesFeature(DependencyRegistry deps)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"MovesFeature.MovesFeature(deps={RuleLog.Shown(deps)})");
        }

        public string Id { get { return FeatureId; } }

        public bool IsEnabled() { return ModSettings.FeatureOn(null); }

        public bool Start()
        {
            _started = true;
            ModLog.State("moves feature", "stopped", "started", "rules only so far (T-006 step a); no RPC registered yet");
            return _started;
        }

        public bool Stop()
        {
            _started = false;
            ModLog.State("moves feature", "started", "stopped", "Enable Mod switched off or the mod unloads");
            return !_started;
        }
    }
}
