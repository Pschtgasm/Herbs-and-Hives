using System.Linq;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Setzt eine Pflanze nach dem Erscheinen auf den Untergrund (Boden, Fels oder Bauteil).
    /// Der Befehl "spawn" setzt alles 1 m zu hoch, und Pflanzen haben keine Schwerkraft.
    /// Laeuft auch beim Laden der Welt, holt also schon schwebende Pflanzen herunter.</summary>
    internal class GroundSnap : MonoBehaviour
    {
        private const float MaxDrop = 10f, Tolerance = 0.05f;

        private void Start()
        {
            Snap();
            Invoke(nameof(Snap), 2f); // beim Laden der Welt kann der Boden noch fehlen
        }

        private void Snap()
        {
            var pos = transform.position;
            float y = pos.y;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(pos, out float ground) && y < ground)
                y = ground; // am Hang im Boden gelandet
            else
            {
                int mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
                var hits = Physics.RaycastAll(pos + Vector3.up * 0.1f, Vector3.down, MaxDrop, mask, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.GetComponentInParent<Pickable>() == null).ToArray(); // sich selbst und andere Pflanzen nicht
                if (hits.Length == 0) return;
                y = hits.Max(h => h.point.y);
            }
            if (Mathf.Abs(y - pos.y) < Tolerance) return;
            pos.y = y;
            transform.position = pos;
            var nview = GetComponent<ZNetView>();
            if (nview != null && nview.IsValid() && nview.IsOwner()) nview.GetZDO().SetPosition(pos);
        }
    }
}
