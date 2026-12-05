using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>A place a body could be, with its walking distances from the main entrance and fire exits.</summary>
    internal class Spot { public Vector3 At; public float Main, Fire, Far; public double Weight; }

    /// <summary>Host: where bodies can go in the interior: its floor area, the spots walkable from the main entrance and
    /// how far each is from the exits, picking one by weight, and a place beside a body.</summary>
    internal static class Spots
    {
        /// <summary>How much floor there is to walk on inside (m2). Interiors are far below the moon's surface.</summary>
        internal static int Floor(int nodes)
        {
            var t = NavMesh.CalculateTriangulation();
            double floor = 0;
            for (int i = 0; i + 2 < t.indices.Length; i += 3)
            {
                Vector3 a = t.vertices[t.indices[i]], b = t.vertices[t.indices[i + 1]], c = t.vertices[t.indices[i + 2]];
                if (a.y < -80f && b.y < -80f && c.y < -80f) floor += Vector3.Cross(b - a, c - a).magnitude / 2f;
            }
            // a modded interior somewhere else: estimate it (there were 16 to 30 m2 for each point monsters walk between)
            return floor >= 100 ? (int)floor : nodes * 18;
        }

        /// <summary>Every place a body could be: walkable from the main entrance, with how far it is from each kind of exit.</summary>
        internal static List<Spot> Find(List<Vector3> nodes)
        {
            var c = Plugin.C;
            var doors = Object.FindObjectsOfType<EntranceTeleport>().Where(d => d != null && !d.isEntranceToBuilding).ToList();
            Vector3 Door(EntranceTeleport d) => d.entrancePoint != null ? d.entrancePoint.position : d.transform.position;
            var main = doors.Where(d => d.entranceId == 0).Select(Door).ToList();
            var fire = doors.Where(d => d.entranceId != 0).Select(Door).ToList();
            if (main.Count == 0) Plugin.Log.LogWarning("No main entrance found inside; its distances don't count on this moon");
            if (main.Count == 0 && fire.Count > 0) main = fire; // still somewhere players can come from

            var spots = new List<Spot>();
            foreach (var n in nodes)
            {
                if (!NavMesh.SamplePosition(n, out var hit, 4f, NavMesh.AllAreas)) continue;
                float m = main.Count == 0 ? 0f : Walk(hit.position, main), f = fire.Count == 0 ? float.NaN : Walk(hit.position, fire);
                if (float.IsInfinity(m)) continue; // can't be reached
                if (main.Count > 0 && m < c.MinFromMain.Value || f < c.MinFromFire.Value) continue;
                spots.Add(new Spot { At = hit.position, Main = m, Fire = f });
            }
            if (spots.Count == 0) { Plugin.Log.LogWarning("Nowhere in this interior fits the distance settings; no bodies here"); return spots; }

            float furthest = Mathf.Max(0.01f, spots.Max(s => s.Main));
            var reachable = spots.Where(s => !float.IsNaN(s.Fire) && !float.IsInfinity(s.Fire)).ToList();
            float furthestFire = reachable.Count == 0 ? 0f : Mathf.Max(0.01f, reachable.Max(s => s.Fire));
            foreach (var s in spots)
            {
                s.Far = s.Main / furthest;
                float fire01 = float.IsInfinity(s.Fire) ? 1f : s.Fire / Mathf.Max(0.01f, furthestFire);
                s.Weight = Mathf.Lerp(c.NearMain.Value, c.FarMain.Value, s.Far) * (float.IsNaN(s.Fire) ? 1f : Mathf.Lerp(c.NearFire.Value, c.FarFire.Value, fire01));
            }
            return spots;
        }

        /// <summary>How far it is to walk to the nearest of these (infinity: there's no way).</summary>
        static float Walk(Vector3 from, List<Vector3> to)
        {
            float best = float.PositiveInfinity;
            var path = new NavMeshPath();
            foreach (var t in to)
            {
                if (!NavMesh.SamplePosition(t, out var end, 5f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
                float d = 0f;
                var p = path.corners;
                for (int i = 1; i < p.Length; i++) d += Vector3.Distance(p[i - 1], p[i]);
                best = Mathf.Min(best, d);
            }
            // mines have an elevator instead of a walkable way to the main entrance: use the straight distance there
            if (float.IsInfinity(best) && Object.FindObjectOfType<MineshaftElevatorController>() != null) best = to.Min(t => Vector3.Distance(from, t));
            return best;
        }

        internal static Spot Pick(System.Random rng, List<Spot> spots)
        {
            double total = spots.Sum(s => s.Weight);
            if (total <= 0) return null; // every weight is 0
            double roll = rng.NextDouble() * total;
            foreach (var s in spots) if ((roll -= s.Weight) < 0) return s;
            return spots.Last(s => s.Weight > 0);
        }

        /// <summary>How far gear and letters are from the middle of their body, and how far from any of its parts.</summary>
        internal const float Near = 0.8f, Far = 1.4f, Clear = 0.6f, Apart = 0.4f;

        /// <summary>Within reach of a body, on the floor where people walk (on the same floor, not through a wall) and clear of it:
        /// at least Clear from every one of its parts and Apart from what's already been put there, so the body doesn't hide it.
        /// If nowhere fits, the place that comes closest.</summary>
        internal static Vector3 Beside(System.Random rng, Vector3 body, IList<Vector3> parts = null, IList<Vector3> taken = null)
        {
            var mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            Vector3 best = body; float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 32; i++)
            {
                double turn = rng.NextDouble() * Math.PI * 2, away = Near + rng.NextDouble() * (Far - Near);
                var want = body + new Vector3((float)(Math.Cos(turn) * away), 0f, (float)(Math.Sin(turn) * away));
                Vector3 at;
                if (NavMesh.SamplePosition(want, out var hit, 0.6f, NavMesh.AllAreas)) at = hit.position;
                else if (Physics.Raycast(want + Vector3.up, Vector3.down, out var floor, 2f, mask, QueryTriggerInteraction.Ignore)) at = floor.point; // floor nobody walks on, still floor
                else continue;
                if (Mathf.Abs(at.y - body.y) > 0.8f || Flat(at - body) < Near - 0.25f) continue; // another floor, or back by the body
                if (Physics.Linecast(body + Vector3.up * 0.4f, at + Vector3.up * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue; // a wall between
                float clear = parts == null || parts.Count == 0 ? Clear : parts.Min(p => Flat(p - at));
                float apart = taken == null || taken.Count == 0 ? Apart : taken.Min(p => Flat(p - at));
                if (clear >= Clear && apart >= Apart) return at;
                float score = Mathf.Min(clear - Clear, apart - Apart);
                if (score > bestScore) { bestScore = score; best = at; }
            }
            return best;
        }

        /// <summary>Distance along the floor, ignoring height.</summary>
        internal static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
