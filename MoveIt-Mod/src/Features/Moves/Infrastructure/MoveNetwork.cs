using System;
using KydlCore.Common;
using KydlCore.Core;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Domain;
using UnityEngine;
using Pose = MoveIt.Features.Moves.Domain.Pose;      // UnityEngine has a Pose too

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The network path of a move (Architecture.md "One move, end to end"): client -> server request, the server decides (MovePipeline) and writes the
    /// ZDO, then every client moves its loaded copy (static objects have no live position sync). Single player / own host takes the same path (the
    /// local game is the server). T-006 slice: player-built pieces only; other kinds are refused with a clear reason until their step.
    /// </summary>
    internal static class MoveNetwork
    {
        internal const string RequestRpc = "MoveIt_MoveRequest", MovedRpc = "MoveIt_Moved", ResultRpc = "MoveIt_MoveResult";
        internal const string KeyField = "MoveIt.key";
        const float DungeonInteriorHeight = 4000f;     // dungeon interiors are built about 5000 m up (GameResearch.md)
        static readonly System.Random Random = new System.Random();

        /// <summary>The last result the server sent this client (test hooks and the tool's message read it).</summary>
        internal static string LastResult { get; private set; } = "<none>";

        /// <summary>Registers the three messages with KydlCore (D-183). Expected outcome: true when all three are known.</summary>
        internal static bool Register()
        {
            bool all = KyRpc.Register(RequestRpc, OnRequest) & KyRpc.Register(MovedRpc, OnMoved) & KyRpc.Register(ResultRpc, OnResult);
            ModLog.Verbose($"MoveNetwork.Register: request / moved / result registered={all}");
            return all;
        }

        /// <summary>Client side: asks the server to move / undo / reset the selected object. Expected outcome: true when the request was sent.</summary>
        internal static bool Send(MoveOp op, ZDOID target, int toolLevel, Pose requested)
        {
            var pkg = new ZPackage();
            pkg.Write((int)op);
            pkg.Write(target);
            pkg.Write(toolLevel);
            PoseConvert.Write(pkg, requested);
            bool sent = KyRpc.ToServer(RequestRpc, pkg);
            ModLog.Decision("move request", sent ? "sent" : "not sent", $"op={op}, target={target}, toolLevel={toolLevel}, requested={requested}");
            return sent;
        }

        /// <summary>Server side: one request from <paramref name="sender"/>.</summary>
        static void OnRequest(long sender, ZPackage pkg)
        {
            var op = (MoveOp)pkg.ReadInt();
            ZDOID id = pkg.ReadZDOID();
            int level = pkg.ReadInt();
            Pose requested = PoseConvert.Read(pkg);
            OperationResponse<MovePlan> r = Decide(sender, op, id, level, requested, out ZDO zdo);
            if (r.IsSuccess)
            {
                Apply(zdo, r.Value);
                HistoryPersistence.MarkDirty();
            }
            Reply(sender, r);
            ModLog.Decision("move request", r.Status.ToString(), $"from={sender}, op={op}, target={id}, toolLevel={level}, requested={requested}, reason={r.Reason}");
        }

        /// <summary>Reads the game into MoveFacts and runs the pipeline. Expected outcome: the pipeline's response (or a rejection when the object is gone).</summary>
        static OperationResponse<MovePlan> Decide(long sender, MoveOp op, ZDOID id, int level, Pose requested, out ZDO zdo)
        {
            zdo = ZDOMan.instance == null ? null : ZDOMan.instance.GetZDO(id);
            GameObject prefab = zdo == null || ZNetScene.instance == null ? null : ZNetScene.instance.GetPrefab(zdo.GetPrefab());
            OperationResponse<MovePlan> result;
            if (zdo == null) result = OperationResponse<MovePlan>.Rejected("the object no longer exists");
            else if (prefab == null || prefab.GetComponent<Piece>() == null) result = OperationResponse<MovePlan>.Rejected("only player-built pieces can be moved yet");
            else
            {
                Pose current = PoseConvert.From(zdo.GetPosition(), zdo.GetRotation());
                bool hosts = sender == ZDOMan.GetSessionID();
                ZNetPeer peer = ZNet.instance == null ? null : ZNet.instance.GetPeer(sender);
                string host = peer == null || peer.m_socket == null ? null : peer.m_socket.GetHostName();
                bool admin = host != null && ZNet.instance.IsAdmin(host);
                bool entrance = prefab.GetComponentInChildren<Teleport>(true) != null;
                bool interior = current.Y > DungeonInteriorHeight;
                var facts = new MoveFacts(op, MoveKind.Piece, LocationTier.Other, level, hosts, admin, entrance, interior, current, requested);
                ObjectHistory history = op == MoveOp.Move ? HistoryStore.GetOrStart(KeyOf(zdo), current) : HistoryStore.Find(KeyOf(zdo));
                result = history == null ? OperationResponse<MovePlan>.Rejected(HistoryRules.NotMoved) : MovePipeline.Decide(facts, history);
                ModLog.Verbose($"MoveNetwork.Decide: prefab={prefab.name}, host={(host ?? "<local>")}, facts=({facts})");
            }
            ModLog.Verbose($"MoveNetwork.Decide(sender={sender}, op={op}, id={id}): returns {result}");
            return result;
        }

        /// <summary>MoveIt's own key of the object (made on the first move; ZDOIDs do not survive a world reload).</summary>
        static long KeyOf(ZDO zdo)
        {
            long key = zdo.GetLong(KeyField, 0L);
            if (key == 0L)
            {
                var bytes = new byte[8];
                Random.NextBytes(bytes);
                key = BitConverter.ToInt64(bytes, 0) | 1L;      // never 0 (0 = no key)
                zdo.Set(KeyField, key);
                ModLog.State("move key", "<none>", key.ToString(), $"first move of {zdo.m_uid}");
            }
            ModLog.Verbose($"MoveNetwork.KeyOf({zdo.m_uid}): {key}");
            return key;
        }

        /// <summary>Server: writes the new pose into the ZDO (owner first) and tells every client.</summary>
        static void Apply(ZDO zdo, MovePlan plan)
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.SetPosition(PoseConvert.Position(plan.To));
            zdo.SetRotation(PoseConvert.Rotation(plan.To));
            var pkg = new ZPackage();
            pkg.Write(zdo.m_uid);
            PoseConvert.Write(pkg, plan.To);
            bool told = KyRpc.ToEverybody(MovedRpc, pkg);
            ModLog.State("object pose", plan.From.ToString(), plan.To.ToString(), $"{plan.Op} of {zdo.m_uid}, clients told={told}, undo steps left {plan.StepsLeft}");
        }

        /// <summary>Every client (the server too): moves its loaded copy; an object not loaded here takes the pose from its ZDO when it loads.</summary>
        static void OnMoved(long sender, ZPackage pkg)
        {
            ZDOID id = pkg.ReadZDOID();
            Pose pose = PoseConvert.Read(pkg);
            GameObject go = ZNetScene.instance == null ? null : ZNetScene.instance.FindInstance(id);
            int supportCleared = 0;
            if (go != null)
            {
                Vector3 before = go.transform.position;
                Pose beforePose = PoseConvert.From(before, go.transform.rotation);
                go.transform.SetPositionAndRotation(PoseConvert.Position(pose), PoseConvert.Rotation(pose));
                if (SupportRules.NeedsRefresh(beforePose, pose)) supportCleared = SupportRefresh.Refresh(go, before);
            }
            ModLog.Verbose($"MoveNetwork.OnMoved(from={sender}, id={id}): pose {pose}, loaded here={go != null}, support caches cleared={supportCleared}");
        }

        /// <summary>Server -> requester: the outcome in one line.</summary>
        static void Reply(long requester, OperationResponse<MovePlan> r)
        {
            var pkg = new ZPackage();
            pkg.Write(r.IsSuccess);
            pkg.Write(r.Reason ?? "");
            bool sent = KyRpc.ToPeer(requester, ResultRpc, pkg);
            ModLog.Verbose($"MoveNetwork.Reply(to={requester}): {r.Status} '{r.Reason}', sent={sent}");
        }

        /// <summary>Requester: remembers the outcome (the tool shows it in step d).</summary>
        static void OnResult(long sender, ZPackage pkg)
        {
            bool ok = pkg.ReadBool();
            string reason = pkg.ReadString();
            LastResult = (ok ? "ok: " : "refused: ") + reason;
            ModLog.Info($"MoveNetwork: move {LastResult}");
        }
    }
}
