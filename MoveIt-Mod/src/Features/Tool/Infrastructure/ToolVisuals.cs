using System.Collections.Generic;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;
using MoveIt.Features.Moves.Infrastructure;
using UnityEngine;
using Pose = MoveIt.Features.Moves.Domain.Pose;
using MoveIt.Core;

namespace MoveIt.Features.Tool.Infrastructure
{
    /// <summary>
    /// What the player sees while the tool is held (D-006 / D-009): a see-through ghost copy of the picked piece (green = the move would be accepted, red = it
    /// would not) and a red dashed box at the ORIGINAL spot. Both are local, visual only copies: no ZNetView is created and every collider and script is removed.
    /// </summary>
    internal sealed class ToolVisuals
    {
        static readonly Color Green = new Color(0.2f, 1f, 0.3f, 0.45f), Red = new Color(1f, 0.15f, 0.1f, 0.45f);
        const float DashLength = 0.35f, GapLength = 0.25f;

        GameObject _ghost, _outline;
        Material _ghostMaterial;

        internal bool HasGhost => _ghost != null;

        /// <summary>Makes the ghost from the picked piece's own prefab and the outline from its bounds at the original spot. Expected outcome: true when the ghost exists.</summary>
        internal bool Begin(GameObject piece, Pose original)
        {
            End();
            ZNetView view = piece != null ? piece.GetComponent<ZNetView>() : null;
            ZDO zdo = view != null ? view.GetZDO() : null;
            GameObject prefab = zdo != null && ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(zdo.GetPrefab()) : null;
            if (prefab == null) { ModLog.Warn("ToolVisuals.Begin: no prefab for " + (piece != null ? piece.name : "<null>") + " - no ghost"); return false; }

            bool isLocation = prefab.GetComponent<LocationProxy>() != null;
            Bounds local = isLocation ? LocationBox(piece) : LocalBounds(prefab);
            _ghostMaterial = MakeMaterial(Green);
            if (isLocation)
            {
                // a location's own prefab is empty: the ghost is a see-through box of its footprint
                _ghost = new GameObject("MoveItGhost");
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(cube.GetComponent<Collider>());
                cube.transform.SetParent(_ghost.transform, false);
                cube.transform.localPosition = local.center;
                cube.transform.localScale = local.size;
                cube.GetComponent<Renderer>().sharedMaterial = _ghostMaterial;
            }
            else
            {
                ZNetView.m_forceDisableInit = true;
                try { _ghost = Object.Instantiate(prefab); } finally { ZNetView.m_forceDisableInit = false; }
                _ghost.name = "MoveItGhost";
                StripToVisual(_ghost);
                foreach (Renderer r in _ghost.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _ghostMaterial;
                    r.sharedMaterials = mats;
                }
            }
            _outline = MakeOutline(local, PoseConvert.Position(original), PoseConvert.Rotation(original));
            ModLog.Verbose("ToolVisuals.Begin: ghost of " + prefab.name + ", box size " + local.size);
            return true;
        }

        /// <summary>Puts the ghost at the requested pose and colours it by the verdict.</summary>
        internal void Show(Pose requested, PlacementVerdict verdict)
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.Show", 2d, $"ToolVisuals.Show(requested={requested}, verdict={verdict})");
            if (_ghost == null) { if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.Show:55", 2d, $"ToolVisuals.Show: returns (line 55) - inputs (requested={requested}, verdict={verdict})"); return; }
            _ghost.transform.SetPositionAndRotation(PoseConvert.Position(requested), PoseConvert.Rotation(requested));
            if (_ghostMaterial != null) _ghostMaterial.color = verdict == PlacementVerdict.Ok ? Green : Red;
        }

        /// <summary>Moves the red dashed box to the original spot the server reported.</summary>
        internal void SetOriginal(Pose original)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"ToolVisuals.SetOriginal(original={original}, outline={_outline != null})");
            if (_outline != null) _outline.transform.SetPositionAndRotation(PoseConvert.Position(original), PoseConvert.Rotation(original));
        }

        /// <summary>Removes the ghost (the outline stays while the object is selected).</summary>
        internal void HideGhost()
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.HideGhost", 2d, $"ToolVisuals.HideGhost(hadGhost={_ghost != null})");
            if (_ghost != null) Object.Destroy(_ghost);
            _ghost = null;
        }

        /// <summary>Removes the ghost and the outline.</summary>
        internal void End()
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.End", 2d, $"ToolVisuals.End(ghost={_ghost != null}, outline={_outline != null})");
            HideGhost();
            if (_outline != null) Object.Destroy(_outline);
            _outline = null;
        }

        static void StripToVisual(GameObject go)
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.StripToVisual", 2d, $"ToolVisuals.StripToVisual(go={go})");
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>()) Object.Destroy(m);
            foreach (ParticleSystem p in go.GetComponentsInChildren<ParticleSystem>()) Object.Destroy(p);
            foreach (Light l in go.GetComponentsInChildren<Light>()) Object.Destroy(l);
        }

        static Material MakeMaterial(Color color)
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.MakeMaterial", 2d, $"ToolVisuals.MakeMaterial(color={color})");
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            { var makeMaterial = new Material(shader) { color = color }; if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.MakeMaterial:90", 2d, $"ToolVisuals.MakeMaterial: returns {makeMaterial} (line 90)"); return makeMaterial; }
        }

        /// <summary>The box of a location in its own space: its radius on the ground, 6 m high (the exact footprint is measured by the server for the ground work).</summary>
        static Bounds LocationBox(GameObject proxy)
        {
            Location loc = proxy != null ? proxy.GetComponentInChildren<Location>() : null;
            float r = loc != null ? loc.m_exteriorRadius : 12f;
            var box = new Bounds(new Vector3(0f, 3f, 0f), new Vector3(2f * r, 6f, 2f * r));
            ModLog.Verbose($"ToolVisuals.LocationBox: radius {r:F1} (location component found={loc != null})");
            return box;
        }

        static Bounds LocalBounds(GameObject prefab)
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.LocalBounds", 2d, $"ToolVisuals.LocalBounds(prefab={prefab})");
            Renderer[] rs = prefab.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { var localBounds = new Bounds(Vector3.zero, Vector3.one); if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.LocalBounds:97", 2d, $"ToolVisuals.LocalBounds: returns {localBounds} (line 97)"); return localBounds; }
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Vector3 centre = prefab.transform.InverseTransformPoint(b.center);
            { var localBoundsResult = new Bounds(centre, b.size); if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.LocalBounds:101", 2d, $"ToolVisuals.LocalBounds: returns {localBoundsResult} (line 101)"); return localBoundsResult; }
        }

        /// <summary>The 12 box edges as dashes (a line-topology mesh), at the given pose.</summary>
        static GameObject MakeOutline(Bounds box, Vector3 position, Quaternion rotation)
        {
            if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.MakeOutline", 2d, $"ToolVisuals.MakeOutline(box={box}, position={position}, rotation={rotation})");
            Vector3 c = box.center, e = box.extents;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            int[][] edges = { new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 }, new[] { 6, 7 }, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 },
                              new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 } };
            var verts = new List<Vector3>();
            var idx = new List<int>();
            foreach (int[] edge in edges)
            {
                Vector3 a = corners[edge[0]], b = corners[edge[1]];
                float len = Vector3.Distance(a, b);
                for (float d = 0f; d < len; d += DashLength + GapLength)
                {
                    float end = Mathf.Min(d + DashLength, len);
                    idx.Add(verts.Count); verts.Add(Vector3.Lerp(a, b, d / len));
                    idx.Add(verts.Count); verts.Add(Vector3.Lerp(a, b, end / len));
                }
            }
            var mesh = new Mesh { name = "MoveItOutline" };
            mesh.SetVertices(verts);
            mesh.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
            var go = new GameObject("MoveItOriginalOutline");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MakeMaterial(new Color(1f, 0.1f, 0.1f, 1f));
            go.transform.SetPositionAndRotation(position, rotation);
            { var makeOutline = go; if (RuleLog.IsOn()) ModLog.Every("ToolVisuals.MakeOutline:135", 2d, $"ToolVisuals.MakeOutline: returns {makeOutline} (line 135)"); return makeOutline; }
        }
    }
}
