using System.Linq;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Marks a raised body, and keeps it looking like itself if something else changes it. If Mirage decides how it
    /// looks, it has no Look and only marks it. (Mirage keeps its own record of whose voice to use, so clearing the
    /// game's doesn't stop it talking.)</summary>
    internal class RaisedLook : MonoBehaviour
    {
        public BodyLook Look;
        MaskedPlayerEnemy mimic;
        readonly Material[] mine = new Material[3];
        float next;

        readonly Renderer[] skins = new Renderer[3];

        /// <summary>Its three levels of detail, read again each time into the one array.</summary>
        Renderer[] Skins
        {
            get { skins[0] = mimic.rendererLOD0; skins[1] = mimic.rendererLOD1; skins[2] = mimic.rendererLOD2; return skins; }
        }

        void LateUpdate()
        {
            if (Look == null || Time.time < next) return;
            next = Time.time + 0.25f;
            if (mimic == null) mimic = GetComponent<MaskedPlayerEnemy>();
            if (mimic == null) return;
            // with a player set, the game hides the mimic while that player's own body is lying around
            mimic.mimickingPlayer = null;
            mimic.allowSpawningWithoutPlayer = true;
            var skins = Skins;
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] == null || mine[i] != null && skins[i].sharedMaterial == mine[i]) continue;
                Looks.Paint(skins[i], Look);
                mine[i] = skins[i].sharedMaterial;
            }
            Cosmetics.WearMimic(mimic, Look.Cosmetics);
        }

#if DEBUG
        /// <summary>For the self-test: is it wearing the body's look?</summary>
        internal bool Right => mimic != null && mine.All(m => m != null) && Skins.Select((s, i) => s == null || s.sharedMaterial == mine[i]).All(ok => ok);
#endif
    }
}
